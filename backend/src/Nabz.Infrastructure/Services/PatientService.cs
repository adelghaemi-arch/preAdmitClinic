/*
 File: backend/src/Nabz.Infrastructure/Services/PatientService.cs
 Description: EnsureAdmitted، snapshot Owner، پروفایل/سوابق، chart + خلاصه بالینی visit باز
 Parent Dependencies: IPatientRepository, IFormRepository, IClinicalFormRepository
 */

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Nabz.Application.Abstractions;
using Nabz.Application.Identity;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Application.Patients;
using Nabz.Domain.Entities;
using Nabz.Domain.Enums;
using Nabz.Infrastructure.Forms;

namespace Nabz.Infrastructure.Services;

public sealed class PatientService(
    IPatientRepository patients,
    IPatientProfileRevisionRepository profileRevisions,
    IContractRepository contracts,
    IUserRepository users,
    IPersonRepository persons,
    IFormRepository forms,
    IClinicalFormRepository clinicalForms,
    IEvidenceRepository evidence,
    IClinicRepository clinics,
    IPathwayCatalogRepository pathwayCatalog,
    IStaffNoticeService staffNotices,
    IChartReadModelQueue chartReadModelQueue,
    IUnitOfWork uow) : IPatientService
{
    /// <summary>با تغییر شکل PatientChartDto این عدد را بالا ببرید تا cache کهنه rebuild شود.</summary>
    public const int ChartShellSchemaVersion = 1;

    /// <summary>با تغییر شکل ClinicalChartSummaryDto این عدد را بالا ببرید تا فلت کهنه rebuild شود.</summary>
    public const int ClinicalChartSummarySchemaVersion = 1;

    private static readonly JsonSerializerOptions ClinicalSummaryJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public Task<PatientDto> AdmitContractMemberAsync(Guid memberId, CancellationToken ct = default)
        => EnsureAdmittedFromMemberAsync(memberId, ct);

    public async Task<PatientDto> EnsureAdmittedFromMemberAsync(Guid memberId, CancellationToken ct = default)
    {
        var member = await contracts.GetMemberByIdAsync(memberId, ct)
            ?? throw new InvalidOperationException("عضو قرارداد یافت نشد.");
        var roster = member.Person ?? throw new InvalidOperationException("هویت عضو بارگذاری نشد.");
        // گیت تکمیل: بدون موبایل/جنسیت/کدملی معتبر پذیرش عملیاتی ممنوع
        var missing = RosterCompleteness.MissingFields(roster);
        if (missing.Count > 0)
            throw new InvalidOperationException("داده عضو ناقص است: " + string.Join("، ", missing));

        var contract = await contracts.GetByIdAsync(member.ContractId, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");

        // همیشه NID نرمال برای جلوگیری از پرونده تکراری به‌خاطر صفر پیشوند اکسل
        var nid = IranNationalId.Normalize(roster.NationalId);
        roster.NationalId = nid;
        var canonicalPerson = await persons.GetByNationalIdAsync(nid, ct);
        if (canonicalPerson is not null && canonicalPerson.Id != roster.Id)
        {
            // عضو باید همان Person کدملی باشد — هم‌تراز import/Ensure
            member.PersonId = canonicalPerson.Id;
            member.Person = canonicalPerson;
            roster = canonicalPerson;
        }

        if (member.LinkedPatientId is Guid existingId)
        {
            var existing = await patients.GetByIdAsync(existingId, ct);
            if (existing is not null)
            {
                SyncPatientFromMember(existing, member);
                member.UpdatedAt = DateTime.UtcNow;
                await uow.SaveChangesAsync(ct);
                return Map(existing, member.ScheduledVisitDate);
            }
        }

        var byNational = await patients.GetByNationalIdAsync(nid, contract.ClinicId, ct);
        if (byNational is not null)
        {
            // تکراری: فقط لینک قرارداد — Patient جدید ساخته نمی‌شود
            member.LinkedPatientId = byNational.Id;
            SyncPatientFromMember(byNational, member);
            member.UpdatedAt = DateTime.UtcNow;
            await uow.SaveChangesAsync(ct);
            return Map(byNational, member.ScheduledVisitDate);
        }

        var phone = IranMobile.Normalize(roster.Mobile);
        PersonEnsureHelper.ApplyRosterToPerson(roster, PersonEnsureHelper.FromPerson(roster) with { Mobile = phone, NationalId = nid });

        // هویت مالک فقط با کدملی — موبایل تکراری نباید دو بیمار را یکی کند
        var owner = await users.GetByNationalIdAsync(nid, ct);
        var patient = new Patient
        {
            ClinicId = contract.ClinicId,
            PersonId = roster.Id,
            Person = roster,
            OwnerUserId = owner?.Id,
            LinkedContractMemberId = member.Id,
            MaritalStatus = MaritalStatusNormalizer.Normalize(member.MaritalStatus) ?? member.MaritalStatus,
            AssignedPathwayCode = member.AssignedPathwayCode,
            AssignedPathwayTitle = member.AssignedPathwayTitle,
            QrToken = Guid.NewGuid().ToString("N"),
            IntakeCompleted = false
        };
        await patients.AddAsync(patient, ct);

        if (owner is null)
        {
            owner = new User
            {
                PersonId = roster.Id,
                Person = roster,
                IsActive = true
            };
            await users.AddAsync(owner, ct);
            users.AddRole(new UserRoleAssignment { UserId = owner.Id, Role = AppRole.Owner, ClinicId = contract.ClinicId });
            patient.OwnerUserId = owner.Id;
        }
        else
        {
            // همگام Person مالک با roster؛ موبایل Person فقط اگر خالی — تا OTP چندهویتی نشکند
            var ownerPerson = owner.Person;
            if (string.IsNullOrWhiteSpace(ownerPerson.FirstName)) ownerPerson.FirstName = roster.FirstName;
            if (string.IsNullOrWhiteSpace(ownerPerson.LastName)) ownerPerson.LastName = roster.LastName;
            ownerPerson.BirthDate ??= roster.BirthDate;
            if (string.IsNullOrWhiteSpace(ownerPerson.Mobile) && IranMobile.IsValid(phone))
                ownerPerson.Mobile = phone;
            ownerPerson.UpdatedAt = DateTime.UtcNow;
            owner.UpdatedAt = DateTime.UtcNow;
            if (patient.OwnerUserId is null)
                patient.OwnerUserId = owner.Id;
        }

        member.LinkedPatientId = patient.Id;
        member.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return Map(patient, member.ScheduledVisitDate);
    }

    public async Task<PatientDto?> GetAsync(Guid patientId, CancellationToken ct = default)
    {
        var p = await patients.GetByIdAsync(patientId, ct);
        return p is null ? null : await MapAsync(p, ct);
    }

    public async Task<PatientDto?> LookupByNationalIdAsync(Guid clinicId, string nationalId, CancellationToken ct = default)
    {
        var nid = IranNationalId.Normalize(nationalId);
        var p = await patients.GetByNationalIdAsync(nid, clinicId, ct);
        return p is null ? null : await MapAsync(p, ct);
    }

    public async Task<AdmissionLookupDto> AdmissionLookupByNationalIdAsync(Guid clinicId, string nationalId, CancellationToken ct = default)
    {
        const string notInContractMsg =
            "کد ملی شما در هیچ قراردادی یافت نشد. لطفا با سازمان خود جهت ثبت اطلاعات تماس حاصل فرمایید.";
        var nid = IranNationalId.Normalize(nationalId);
        var patient = await patients.GetByNationalIdAsync(nid, clinicId, ct);
        var member = await contracts.FindActiveMemberByNationalIdAsync(clinicId, nid, ct);
        var inContract = member is not null;

        if (patient is not null)
            return new AdmissionLookupDto(true, true, inContract, false, null, await MapAsync(patient, ct));

        if (inContract)
            return new AdmissionLookupDto(true, false, true, false, null, null);

        // بدون عضویت قرارداد فعال: پذیرش walk-in مجاز نیست
        return new AdmissionLookupDto(true, false, false, true, notInContractMsg, null);
    }

    public async Task<IReadOnlyList<PatientDto>> SearchAsync(Guid clinicId, string? query, int take = 50, CancellationToken ct = default)
    {
        var list = await patients.SearchAsync(clinicId, query, take, ct);
        return list.Select(p => Map(p)).ToList();
    }

    public async Task<PatientDto?> GetForOwnerAsync(Guid userId, CancellationToken ct = default)
    {
        var p = await patients.GetByOwnerUserIdAsync(userId, ct);
        return p is null ? null : await MapAsync(p, ct);
    }

    public async Task<OwnerIntakeSnapshotDto?> GetOwnerIntakeSnapshotAsync(Guid userId, CancellationToken ct = default)
    {
        var p = await patients.GetByOwnerUserIdAsync(userId, ct);
        if (p is null) return null;

        string? formStatus = null;
        Guid? formId = null;
        string? formCode = null;
        var formProgressPct = 0;
        var intakeGate = "already_complete";
        string? intakeGateMessage =
            "شما قبلاً پیش‌پذیرش را تکمیل کرده‌اید؛ نیازی به تکرار این مرحله نیست.";
        var clinic = await clinics.GetCurrentAsync(ct);
        if (clinic is not null)
        {
            // فقط Active کانال — نسخه‌های قدیمی Published/Archived وارد گیت intake نشوند
            var formList = await forms.ListChannelFormsAsync(clinic.Id, FormKind.PreAdmit, FormChannel.Active, includeStructure: true, ct);
            var publishedMatching = formList
                .Where(f => FormAudienceEvaluator.MatchesFormAudience(f, p, out _))
                .ToList();

            // اولین فرم مخاطب‌شدهٔ بدون Submitted = سوالات جدید/ناتمام
            foreach (var published in publishedMatching)
            {
                var response = await forms.GetResponseAsync(p.Id, published.Id, ct);
                var status = response?.Status.ToString() ?? "None";
                formId ??= published.Id;
                formCode ??= published.Code;
                formStatus ??= status;
                if (response is null || response.Status != FormResponseStatus.Submitted)
                {
                    intakeGate = "needs_form";
                    intakeGateMessage = null;
                    formId = published.Id;
                    formCode = published.Code;
                    formStatus = status;
                    if (response?.Answers is { Count: > 0 })
                    {
                        var answerMap = response.Answers
                            .GroupBy(a => a.ItemCode, StringComparer.OrdinalIgnoreCase)
                            .ToDictionary(
                                g => g.Key,
                                g => (string?)(g.Last().ValueCode ?? g.Last().ValueRaw),
                                StringComparer.OrdinalIgnoreCase);
                        formProgressPct = FormService.ComputeFormProgressPct(published, p, answerMap);
                    }
                    break;
                }
            }

            if (publishedMatching.Count == 0)
            {
                // بدون فرم مخاطب — اگر intake کامل است پیام تکمیل؛ وگرنه نیاز به فرم عمومی
                if (!p.IntakeCompleted)
                {
                    intakeGate = "needs_form";
                    intakeGateMessage = null;
                }
            }
            else if (intakeGate == "already_complete" && !p.IntakeCompleted)
            {
                // همه submitted ولی فلگ پرونده هنوز false — همگام با واقعیت
                intakeGate = "needs_form";
                intakeGateMessage = null;
            }
        }
        else if (!p.IntakeCompleted)
        {
            intakeGate = "needs_form";
            intakeGateMessage = null;
        }

        var docs = await evidence.ListDocumentGroupsByPatientAsync(p.Id, ct);
        var portrait = await evidence.GetLatestPortraitAsync(p.Id, ct);
        var gps = await evidence.ListGpsByPatientAsync(p.Id, 1, ct);

        var hospitalName = clinic?.Name;
        var hospitalIntroStatus = "not_introduced";
        string? introducedMasked = null;
        DateOnly? scheduledVisitDate = null;
        var person = p.Person;
        var nid = IranNationalId.Normalize(person.NationalId ?? "");
        if (clinic is not null && !string.IsNullOrWhiteSpace(nid))
        {
            var member = await contracts.FindActiveMemberByNationalIdAsync(clinic.Id, nid, ct);
            if (member is not null)
            {
                scheduledVisitDate = member.ScheduledVisitDate;
                // عضو قرارداد هم درصد را نگه می‌دارد؛ اگر از پاسخ فرم صفر بود از اینجا بردار
                if (formProgressPct <= 0 && member.ProfileProgressPct > 0 && !p.IntakeCompleted)
                    formProgressPct = Math.Clamp(member.ProfileProgressPct, 0, 99);
                var introduced = IranMobile.Normalize(
                    string.IsNullOrWhiteSpace(member.IntroducedMobile) ? member.Person.Mobile : member.IntroducedMobile);
                var current = IranMobile.Normalize(person.Mobile ?? "");
                if (!string.IsNullOrWhiteSpace(introduced) &&
                    !string.IsNullOrWhiteSpace(current) &&
                    !string.Equals(introduced, current, StringComparison.Ordinal))
                {
                    hospitalIntroStatus = "mobile_mismatch";
                    introducedMasked = MaskMobile(introduced);
                }
                else
                {
                    hospitalIntroStatus = "introduced";
                }
            }
        }

        if (p.IntakeCompleted || string.Equals(intakeGate, "already_complete", StringComparison.Ordinal))
            formProgressPct = 100;

        var profileComplete = IsProfileComplete(person);
        // itinerary از کاتالوگ مسیر تخصیص‌یافته — مستقل از پذیرش روز مراجعه
        var itinerary = await BuildPathwayItineraryAsync(p, ct);

        return new OwnerIntakeSnapshotDto(
            Map(p, scheduledVisitDate), formStatus, formId, formCode, docs.Count, portrait is not null, gps.Count,
            intakeGate, intakeGateMessage,
            hospitalIntroStatus, hospitalName, introducedMasked, profileComplete,
            // تامنیل اطلاعات پایه روی فرانت با همین کلید از /api/files لود می‌شود
            portrait?.StorageKey, itinerary, formProgressPct);
    }

    public async Task<PathwayItineraryStationDto> ConfirmPathwayStationAsync(
        Guid ownerUserId, Guid stationDefId, CancellationToken ct = default)
    {
        var p = await patients.GetByOwnerUserIdAsync(ownerUserId, ct)
            ?? throw new InvalidOperationException("پرونده یافت نشد.");
        if (!p.IntakeCompleted)
            throw new InvalidOperationException("پس از تکمیل پیش‌پذیرش می‌توانید ایستگاه‌ها را تأیید کنید.");

        var station = await pathwayCatalog.GetStationByIdAsync(stationDefId, ct)
            ?? throw new InvalidOperationException("ایستگاه مسیر یافت نشد.");

        var def = await pathwayCatalog.GetByCodeAsync(
            p.AssignedPathwayCode ?? HealthPathwayTitles.DefaultCode, includeStations: true, ct);
        if (def is null || def.Stations.All(s => s.Id != stationDefId))
            throw new InvalidOperationException("این ایستگاه متعلق به مسیر تخصیص‌یافته شما نیست.");

        var existing = await pathwayCatalog.GetProgressAsync(p.Id, stationDefId, ct);
        if (existing is null)
        {
            await pathwayCatalog.AddProgressAsync(new PatientPathwayStationProgress
            {
                PatientId = p.Id,
                PathwayStationDefId = stationDefId,
                ConfirmedAt = DateTime.UtcNow
            }, ct);
            await uow.SaveChangesAsync(ct);
            existing = await pathwayCatalog.GetProgressAsync(p.Id, stationDefId, ct);
        }

        return new PathwayItineraryStationDto(
            station.Id,
            station.RoomCode,
            station.TitleFa,
            station.StepOrder,
            station.IsOptional,
            true,
            existing?.ConfirmedAt ?? DateTime.UtcNow);
    }

    private async Task<IReadOnlyList<PathwayItineraryStationDto>> BuildPathwayItineraryAsync(
        Patient p, CancellationToken ct)
    {
        var code = string.IsNullOrWhiteSpace(p.AssignedPathwayCode)
            ? HealthPathwayTitles.DefaultCode
            : p.AssignedPathwayCode!;
        var def = await pathwayCatalog.GetByCodeAsync(code, includeStations: true, ct);
        if (def is null || def.Stations.Count == 0)
            return Array.Empty<PathwayItineraryStationDto>();

        var progress = await pathwayCatalog.ListProgressByPatientAsync(p.Id, ct);
        var byStation = progress.ToDictionary(x => x.PathwayStationDefId);
        return def.Stations
            .OrderBy(s => s.StepOrder)
            .Select(s =>
            {
                byStation.TryGetValue(s.Id, out var prog);
                return new PathwayItineraryStationDto(
                    s.Id,
                    s.RoomCode,
                    s.TitleFa,
                    s.StepOrder,
                    s.IsOptional,
                    prog is not null,
                    prog?.ConfirmedAt);
            })
            .ToList();
    }

    public async Task<PatientChartDto?> GetChartAsync(Guid patientId, CancellationToken ct = default)
    {
        var p = await patients.GetByIdAsync(patientId, ct);
        if (p is null) return null;

        var cached = await patients.GetChartReadModelAsync(patientId, ct);
        if (IsFreshChartCache(cached, p))
        {
            try
            {
                var fromCache = JsonSerializer.Deserialize<PatientChartDto>(cached!.ChartJson);
                if (fromCache is not null)
                {
                    await EnsurePreadmitStaffNoticeIfNeededAsync(p, fromCache.FormStatus, ct);
                    return fromCache with
                    {
                        ClinicalSummaries = Array.Empty<ClinicalChartSummaryDto>(),
                        RecentGps = Array.Empty<GpsPointDto>()
                    };
                }
            }
            catch (JsonException)
            {
                await patients.DeleteChartReadModelAsync(patientId, ct);
                await uow.SaveChangesAsync(ct);
            }
        }

        // miss/stale: پاسخ زنده ترتیبی (بدون WhenAll روی یک DbContext) + upsert
        return await BuildAndPersistChartShellAsync(p, ct);
    }

    public async Task RebuildChartReadModelAsync(Guid patientId, CancellationToken ct = default)
    {
        var p = await patients.GetByIdAsync(patientId, ct);
        if (p is null) return;
        await BuildAndPersistChartShellAsync(p, ct);
    }

    public async Task<int> EnqueueStaleChartReadModelsAsync(int take = 50, CancellationToken ct = default)
    {
        var ids = await patients.ListPatientIdsNeedingChartRebuildAsync(ChartShellSchemaVersion, take, ct);
        foreach (var id in ids)
            chartReadModelQueue.EnqueueRebuild(id);
        return ids.Count;
    }

    private static bool IsFreshChartCache(SpecialistChartReadModel? cached, Patient p)
    {
        if (cached is null || string.IsNullOrWhiteSpace(cached.ChartJson)) return false;
        if (cached.SchemaVersion != ChartShellSchemaVersion) return false;
        if (cached.BuiltAt < p.UpdatedAt) return false;
        return true;
    }

    private async Task<PatientChartDto> BuildAndPersistChartShellAsync(Patient p, CancellationToken ct)
    {
        var (formStatus, formId, formCode) = await ResolvePreadmitChartFormAsync(p, ct);
        await EnsurePreadmitStaffNoticeIfNeededAsync(p, formStatus, ct);

        // ترتیبی — همان DbContext scoped تحمل WhenAll ندارد
        var docGroups = await evidence.ListDocumentGroupSummariesByPatientAsync(p.Id, ct);
        var docs = docGroups
            .Select(g => new DocumentGroupDto(g.Id, g.PatientId, g.DocumentType, g.TypeLabelFa, g.FileCount))
            .ToList();
        var portrait = await evidence.GetLatestPortraitAsync(p.Id, ct);
        var openVisit = await clinicalForms.GetOpenVisitAsync(p.ClinicId, p.Id, ct);

        var dto = new PatientChartDto(
            Map(p), formStatus, formId, formCode, docs, portrait?.StorageKey,
            Array.Empty<GpsPointDto>(),
            openVisit?.Id, Array.Empty<ClinicalChartSummaryDto>());

        await patients.UpsertChartReadModelAsync(new SpecialistChartReadModel
        {
            Id = Guid.NewGuid(),
            PatientId = p.Id,
            ClinicId = p.ClinicId,
            ChartJson = JsonSerializer.Serialize(dto),
            BuiltAt = DateTime.UtcNow,
            SchemaVersion = ChartShellSchemaVersion
        }, ct);
        await uow.SaveChangesAsync(ct);
        return dto;
    }

    public async Task<IReadOnlyList<ClinicalChartSummaryDto>> GetClinicalChartSummariesAsync(
        Guid patientId, CancellationToken ct = default)
    {
        var p = await patients.GetByIdAsync(patientId, ct);
        if (p is null) return Array.Empty<ClinicalChartSummaryDto>();
        var openVisit = await clinicalForms.GetOpenVisitAsync(p.ClinicId, p.Id, ct);
        if (openVisit is null) return Array.Empty<ClinicalChartSummaryDto>();

        var stamps = await clinicalForms.ListVisitResponseStampsAsync(openVisit.Id, ct);
        if (stamps.Count == 0) return Array.Empty<ClinicalChartSummaryDto>();

        var cached = await clinicalForms.ListClinicalSummaryReadModelsByVisitAsync(openVisit.Id, ct);
        var byResponse = cached.ToDictionary(x => x.ResponseId);

        var result = new List<ClinicalChartSummaryDto>(stamps.Count);
        foreach (var stamp in stamps)
        {
            if (byResponse.TryGetValue(stamp.Id, out var row)
                && IsFreshClinicalSummary(row, stamp)
                && TryDeserializeClinicalSummary(row.SummaryJson, out var dto)
                && dto is not null)
            {
                result.Add(dto);
                continue;
            }

            var rebuilt = await RebuildClinicalChartSummaryCoreAsync(stamp.Id, ct);
            if (rebuilt is not null)
                result.Add(rebuilt);
        }

        return result;
    }

    public async Task RebuildClinicalChartSummaryAsync(Guid responseId, CancellationToken ct = default)
        => await RebuildClinicalChartSummaryCoreAsync(responseId, ct);

    public async Task<int> EnqueueStaleClinicalChartSummariesAsync(int take = 50, CancellationToken ct = default)
    {
        var ids = await clinicalForms.ListResponseIdsNeedingClinicalSummaryRebuildAsync(
            ClinicalChartSummarySchemaVersion, take, ct);
        foreach (var id in ids)
            chartReadModelQueue.EnqueueClinicalSummaryRebuild(id);
        return ids.Count;
    }

    public async Task<int> EnqueueClinicalSummariesForFormAsync(Guid formId, CancellationToken ct = default)
    {
        var ids = await clinicalForms.ListResponseIdsByFormIdAsync(formId, ct);
        foreach (var id in ids)
            chartReadModelQueue.EnqueueClinicalSummaryRebuild(id);
        return ids.Count;
    }

    private static bool IsFreshClinicalSummary(ClinicalChartSummaryReadModel row, FormResponse stamp)
        => row.SchemaVersion == ClinicalChartSummarySchemaVersion
           && row.SourceUpdatedAt >= stamp.UpdatedAt;

    private static bool TryDeserializeClinicalSummary(string json, out ClinicalChartSummaryDto? dto)
    {
        try
        {
            dto = JsonSerializer.Deserialize<ClinicalChartSummaryDto>(json, ClinicalSummaryJsonOptions);
            return dto is not null;
        }
        catch (JsonException)
        {
            dto = null;
            return false;
        }
    }

    private async Task<ClinicalChartSummaryDto?> RebuildClinicalChartSummaryCoreAsync(
        Guid responseId, CancellationToken ct)
    {
        var response = await clinicalForms.GetResponseWithChartStructureAsync(responseId, ct);
        if (response is null || response.VisitId is null)
            return null;

        var patient = await patients.GetByIdAsync(response.PatientId, ct);
        if (patient is null)
            return null;

        var dto = BuildClinicalChartSummary(response);
        var answers = dto.FilledSections.SelectMany(s => s.Answers).ToList();
        await clinicalForms.UpsertClinicalSummaryReadModelAsync(new ClinicalChartSummaryReadModel
        {
            Id = Guid.NewGuid(),
            PatientId = patient.Id,
            ClinicId = patient.ClinicId,
            VisitId = response.VisitId.Value,
            ResponseId = response.Id,
            FormId = response.FormId,
            FormCode = response.FormCode,
            FormTitle = dto.FormTitle,
            AuthorUserId = response.AuthorUserId ?? Guid.Empty,
            Status = dto.Status,
            SubmittedAt = dto.SubmittedAt,
            FilledCount = dto.FilledCount,
            ItemCount = dto.ItemCount,
            SpecialCount = answers.Count(a => a.IsSpecial),
            RedFlagCount = answers.Count(a => a.IsRedFlag),
            SummaryJson = JsonSerializer.Serialize(dto, ClinicalSummaryJsonOptions),
            SchemaVersion = ClinicalChartSummarySchemaVersion,
            BuiltAt = DateTime.UtcNow,
            SourceUpdatedAt = response.UpdatedAt
        }, ct);
        await uow.SaveChangesAsync(ct);
        return dto;
    }

    public async Task<PatientIntakeStatusDto?> GetIntakeStatusAsync(Guid patientId, CancellationToken ct = default)
    {
        var p = await patients.GetByIdAsync(patientId, ct);
        if (p is null) return null;

        var (formStatus, formId, formCode) = await ResolvePreadmitChartFormAsync(p, ct);
        // ادمین فقط intake-status می‌بیند؛ همان گپ باید اعلان StaffNotice بسازد
        await EnsurePreadmitStaffNoticeIfNeededAsync(p, formStatus, ct);

        var docs = await evidence.ListDocumentGroupsByPatientAsync(p.Id, ct);
        var portrait = await evidence.GetLatestPortraitAsync(p.Id, ct);
        var gps = await evidence.ListGpsByPatientAsync(p.Id, 1, ct);

        // فقط وضعیت و شرح — بدون متن پاسخ پزشکی
        return new PatientIntakeStatusDto(
            Map(p), formStatus, formId, formCode, docs.Count, portrait is not null, gps.Count, p.Description);
    }

    public async Task<PatientDto> UpdatePhoneAsync(Guid patientId, string phone, CancellationToken ct = default)
    {
        var normalized = IranMobile.Normalize(phone);
        if (!IranMobile.IsValid(normalized))
            throw new InvalidOperationException("شماره موبایل نامعتبر است.");

        var p = await patients.GetByIdAsync(patientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");

        p.Person.Mobile = normalized;
        p.Person.UpdatedAt = DateTime.UtcNow;
        p.UpdatedAt = DateTime.UtcNow;

        // زنجیره ورود: User مالک و عضو قرارداد با همان PersonId
        if (p.OwnerUserId is Guid ownerId)
        {
            var owner = await users.GetByIdAsync(ownerId, ct);
            if (owner is not null && owner.PersonId == p.PersonId)
            {
                owner.UpdatedAt = DateTime.UtcNow;
            }
        }

        if (p.LinkedContractMemberId is Guid memberId)
        {
            var member = await contracts.GetMemberByIdAsync(memberId, ct);
            if (member is not null && member.PersonId == p.PersonId)
                member.UpdatedAt = DateTime.UtcNow;
        }

        await uow.SaveChangesAsync(ct);
        chartReadModelQueue.EnqueueRebuild(patientId);
        return Map(p);
    }

    public async Task<PatientDto> UpdateHomeAddressAsync(
        Guid patientId,
        Guid actingUserId,
        UpdatePatientHomeAddressRequest body,
        CancellationToken ct = default)
    {
        var err = ResidenceAddressParser.ValidateHomeRequest(body);
        if (err is not null)
            throw new InvalidOperationException(err);

        var p = await patients.GetByIdAsync(patientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");
        // فقط مالک پرونده آدرس منزل را عوض می‌کند
        if (p.OwnerUserId != actingUserId)
            throw new UnauthorizedAccessException("فقط مالک پرونده مجاز است.");

        var before = PatientProfileDiff.SnapshotHome(p);
        ResidenceAddressParser.ApplyToPatient(p, body);
        var after = PatientProfileDiff.SnapshotHome(p);
        var revs = PatientProfileDiff.Build(p.Id, actingUserId, "companion_map", before, after);
        if (revs.Count > 0)
            await profileRevisions.AddRangeAsync(revs, ct);
        await uow.SaveChangesAsync(ct);
        chartReadModelQueue.EnqueueRebuild(patientId);
        return Map(p);
    }

    public Task<PatientDto> UpdateMyProfileAsync(Guid ownerUserId, UpdatePatientProfileRequest body, CancellationToken ct = default)
        => UpdateProfileCoreAsync(ownerUserId, body, allowGender: false, requireOwnerMatch: true, source: "owner_profile", ct);

    public Task<PatientDto> UpdateProfileAsync(
        Guid patientId, Guid actingUserId, UpdatePatientProfileRequest body, bool allowGender, CancellationToken ct = default)
        => UpdateProfileCoreAsync(actingUserId, body, allowGender, requireOwnerMatch: false, source: "admin", ct, patientId);

    public async Task<PatientDto> DismissJourneyIntroAsync(Guid ownerUserId, CancellationToken ct = default)
    {
        var p = await patients.GetByOwnerUserIdAsync(ownerUserId, ct)
            ?? throw new InvalidOperationException("پروندهٔ سلامتجو برای این حساب یافت نشد.");
        // مایلستون intro — فقط یک‌بار؛ بدون revision پروفایل
        if (!p.JourneyIntroSeen)
        {
            p.JourneyIntroSeen = true;
            p.UpdatedAt = DateTime.UtcNow;
            await uow.SaveChangesAsync(ct);
        }
        return Map(p);
    }

    public async Task<IReadOnlyList<PatientProfileRevisionDto>> ListProfileRevisionsAsync(
        Guid patientId, int take = 100, CancellationToken ct = default)
    {
        var list = await profileRevisions.ListByPatientAsync(patientId, Math.Clamp(take, 1, 500), ct);
        return list.Select(x => new PatientProfileRevisionDto(
            x.Id, x.At, x.Field, x.OldValue, x.NewValue, x.ChangedByUserId, x.Source)).ToList();
    }

    public async Task SyncOpenDraftDemographicsAsync(Guid patientId, CancellationToken ct = default)
    {
        var patient = await patients.GetByIdAsync(patientId, ct);
        if (patient is null) return;
        var allForms = await forms.ListChannelFormsAsync(patient.ClinicId, FormKind.PreAdmit, FormChannel.Active, includeStructure: true, ct);
        foreach (var f in allForms)
        {
            var response = await forms.GetResponseAsync(patientId, f.Id, ct);
            if (response is null || response.Status != FormResponseStatus.Draft) continue;
            PatchDraftAnswer(response, f, "_BASE_birthDate", patient.Person.BirthDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            // draft با مقدار نرمال‌شده تا select کاتالوگ خالی نماند
            PatchDraftAnswer(response, f, "_BASE_maritalStatus",
                MaritalStatusNormalizer.Normalize(patient.MaritalStatus) ?? patient.MaritalStatus, asCode: true);
            if (patient.HomeLat is not null && patient.HomeLon is not null && !string.IsNullOrWhiteSpace(patient.HomeAddress))
            {
                var json = JsonSerializer.Serialize(new
                {
                    lat = patient.HomeLat,
                    lon = patient.HomeLon,
                    address = patient.HomeAddress,
                    plaque = patient.HomePlaque ?? "",
                    unit = patient.HomeUnit,
                    postalCode = patient.HomePostalCode
                });
                PatchDraftAnswer(response, f, "_BASE_residence", json);
            }
            response.UpdatedAt = DateTime.UtcNow;
        }
        await uow.SaveChangesAsync(ct);
    }

    private async Task<PatientDto> UpdateProfileCoreAsync(
        Guid actingUserId,
        UpdatePatientProfileRequest body,
        bool allowGender,
        bool requireOwnerMatch,
        string source,
        CancellationToken ct,
        Guid? patientId = null)
    {
        Patient? p;
        if (requireOwnerMatch)
        {
            p = await patients.GetByOwnerUserIdAsync(actingUserId, ct)
                ?? throw new InvalidOperationException("پروندهٔ سلامتجو برای این حساب یافت نشد.");
        }
        else
        {
            p = await patients.GetByIdAsync(patientId ?? Guid.Empty, ct)
                ?? throw new InvalidOperationException("بیمار یافت نشد.");
        }

        if (body.ApplyHome)
        {
            if (body.HomeLat is null || body.HomeLon is null || string.IsNullOrWhiteSpace(body.HomeAddress))
                throw new InvalidOperationException("برای ذخیرهٔ آدرس، مختصات و متن آدرس الزامی است.");
            var homeErr = ResidenceAddressParser.ValidateHomeRequest(new UpdatePatientHomeAddressRequest(
                body.HomeLat.Value, body.HomeLon.Value, body.HomeAddress,
                body.HomePlaque, body.HomeUnit, body.HomePostalCode));
            if (homeErr is not null) throw new InvalidOperationException(homeErr);
        }

        var before = PatientProfileDiff.SnapshotDemographics(p);

        if (body.FirstName is not null && body.FirstName.Trim().Length < 2)
            throw new InvalidOperationException("نام حداقل ۲ حرف باشد.");
        if (body.LastName is not null && body.LastName.Trim().Length < 2)
            throw new InvalidOperationException("نام‌خانوادگی حداقل ۲ حرف باشد.");

        PersonEnsureHelper.ApplyDemographicsToPerson(
            p.Person,
            body.FirstName,
            body.LastName,
            body.BirthDate,
            body.ClearBirthDate,
            body.Gender,
            allowGender,
            body.FatherName);

        if (body.MaritalStatus is not null)
        {
            // خالی = پاک کردن؛ مقدار غیرکانونیکال رد می‌شود
            if (string.IsNullOrWhiteSpace(body.MaritalStatus))
                p.MaritalStatus = null;
            else
                p.MaritalStatus = MaritalStatusNormalizer.Normalize(body.MaritalStatus)
                    ?? throw new InvalidOperationException("وضعیت تأهل نامعتبر است.");
        }

        if (body.ApplyHome)
        {
            ResidenceAddressParser.ApplyToPatient(p, new UpdatePatientHomeAddressRequest(
                body.HomeLat!.Value, body.HomeLon!.Value, body.HomeAddress!,
                body.HomePlaque, body.HomeUnit, body.HomePostalCode));
        }

        p.UpdatedAt = DateTime.UtcNow;
        var after = PatientProfileDiff.SnapshotDemographics(p);
        var revs = PatientProfileDiff.Build(p.Id, actingUserId, source, before, after);
        if (revs.Count > 0)
            await profileRevisions.AddRangeAsync(revs, ct);

        // همگام Person مالک وقتی همان PersonId است
        if (p.OwnerUserId is Guid ownerId)
        {
            var owner = await users.GetByIdAsync(ownerId, ct);
            if (owner is not null && owner.PersonId == p.PersonId)
                owner.UpdatedAt = DateTime.UtcNow;
        }

        await uow.SaveChangesAsync(ct);
        chartReadModelQueue.EnqueueRebuild(p.Id);
        await SyncOpenDraftDemographicsAsync(p.Id, ct);
        return Map(p);
    }

    private static void PatchDraftAnswer(
        FormResponse response,
        FormDefinition form,
        string suffix,
        string? value,
        bool asCode = false)
    {
        if (value is null) return;
        var hit = response.Answers.FirstOrDefault(a =>
            a.ItemCode.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
        if (hit is null)
        {
            // از ساختار فرم یا پاسخ موجود — حتی وقتی Answers خالی است
            var itemCode = form.Items
                .Select(i => i.Code)
                .FirstOrDefault(c => c.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
            if (itemCode is null)
            {
                var sample = response.Answers.FirstOrDefault(a =>
                    a.ItemCode.Contains("_BASE_", StringComparison.Ordinal));
                if (sample is null) return;
                var prefix = sample.ItemCode[..sample.ItemCode.IndexOf("_BASE_", StringComparison.Ordinal)];
                itemCode = prefix + suffix;
            }
            hit = new FormAnswer { ResponseId = response.Id, ItemCode = itemCode };
            response.Answers.Add(hit);
        }
        if (asCode) { hit.ValueCode = value; hit.ValueRaw = value; }
        else { hit.ValueRaw = value; hit.ValueCode = null; }
    }

    /// <summary>لینک چندقراردادی: پکیج و اشاره‌گر عضو؛ هویت فقط وقتی PersonId یکی است روی همان Person.</summary>
    private void SyncPatientFromMember(Patient patient, ContractMember member)
    {
        patient.AssignedPathwayCode = member.AssignedPathwayCode;
        patient.AssignedPathwayTitle = member.AssignedPathwayTitle;
        patient.LinkedContractMemberId = member.Id;

        // Person جدا یعنی دادهٔ ناسازگار؛ رونویسی هویت پرونده از رستر ممنوع
        if (patient.PersonId == member.PersonId)
            PersonEnsureHelper.ApplyRosterToPerson(patient.Person, PersonEnsureHelper.FromPerson(member.Person));

        patient.UpdatedAt = DateTime.UtcNow;
    }

    private async Task<PatientDto> MapAsync(Patient p, CancellationToken ct, DateOnly? scheduledVisitDate = null)
    {
        var visit = scheduledVisitDate;
        // تاریخ مراجعه از عضو لینک‌شده برای بنر پیش‌پذیرش
        if (visit is null && p.LinkedContractMemberId is Guid memberId)
        {
            var member = await contracts.GetMemberByIdAsync(memberId, ct);
            visit = member?.ScheduledVisitDate;
        }
        return Map(p, visit);
    }

    /// <summary>UC-ADM-48 / UC-PLT-19 — IntakeCompleted بدون Submitted → اعلان Admin/Platform.</summary>
    private async Task EnsurePreadmitStaffNoticeIfNeededAsync(Patient p, string? formStatus, CancellationToken ct)
    {
        if (!p.IntakeCompleted) return;
        if (string.Equals(formStatus, FormResponseStatus.Submitted.ToString(), StringComparison.OrdinalIgnoreCase))
            return;
        var display = PersonName.Display(p.Person?.FirstName, p.Person?.LastName);
        await staffNotices.EnsurePreadmitSummaryMissingAsync(p.ClinicId, p.Id, display, ct);
    }

    /// <summary>
    /// UC-SPC-04/05 — فرم Active مخاطب + پاسخ Submitted حتی اگر روی نسخهٔ قبلی Code باشد.
    /// </summary>
    private async Task<(string? FormStatus, Guid? FormId, string? FormCode)> ResolvePreadmitChartFormAsync(
        Patient p, CancellationToken ct)
    {
        var formList = await forms.ListChannelFormsAsync(p.ClinicId, FormKind.PreAdmit, FormChannel.Active, false, ct);
        var published = formList.FirstOrDefault(f => FormAudienceEvaluator.MatchesFormAudience(f, p, out _))
                        ?? formList.FirstOrDefault();

        FormResponse? preadmit = null;
        Guid? formId = published?.Id;
        string? formCode = published?.Code;

        // فقط وضعیت/FormId — Answers در GetChart لازم نیست (پاسخ جدا از /forms/.../response می‌آید)
        if (published is not null)
        {
            preadmit = await forms.GetResponseAsync(p.Id, published.Id, ct, includeAnswers: false);
            if (preadmit is null || preadmit.Status != FormResponseStatus.Submitted)
                preadmit = await forms.GetLatestSubmittedPreadmitAsync(
                    p.Id, published.Code, ct, includeAnswers: false) ?? preadmit;
        }

        if (preadmit is null || preadmit.Status != FormResponseStatus.Submitted)
            preadmit = await forms.GetLatestSubmittedPreadmitAsync(
                p.Id, null, ct, includeAnswers: false) ?? preadmit;

        if (preadmit is not null && preadmit.Status == FormResponseStatus.Submitted)
        {
            return (
                preadmit.Status.ToString(),
                preadmit.FormId,
                string.IsNullOrWhiteSpace(preadmit.FormCode) ? formCode : preadmit.FormCode);
        }

        if (preadmit is not null)
            return (preadmit.Status.ToString(), formId, formCode);

        return (published is null ? null : "None", formId, formCode);
    }

    /// <summary>UC-SPC-15 — شمارش/مرور فقط یافتهٔ تخصصی؛ دموگرافیک و متا مثل خلاصه پیش‌پذیرش حذف می‌شوند.</summary>
    internal static ClinicalChartSummaryDto BuildClinicalChartSummary(FormResponse r)
    {
        var form = r.Form;
        var items = form?.Items ?? [];
        var sectionsById = (form?.Sections ?? []).ToDictionary(s => s.Id);
        var itemsByCode = items.ToDictionary(i => i.Code, StringComparer.OrdinalIgnoreCase);
        var skippedCodes = r.Answers
            .Where(a => a.SkippedByRule)
            .Select(a => a.ItemCode)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // فقط آیتم‌های تخصصی در مخرج پر/ناقص (نه نام/جنس/شناسه/تاریخ مراجعه)
        var specialtyItems = items
            .Where(i =>
            {
                sectionsById.TryGetValue(i.SectionId, out var sec);
                return !IsChartGlanceNoiseItem(i, sec);
            })
            .ToList();

        var specialtyFilled = r.Answers
            .Where(a => !a.SkippedByRule
                        && (!string.IsNullOrWhiteSpace(a.ValueCode) || !string.IsNullOrWhiteSpace(a.ValueRaw))
                        && itemsByCode.TryGetValue(a.ItemCode, out var item)
                        && (sectionsById.TryGetValue(item.SectionId, out var sec)
                            ? !IsChartGlanceNoiseItem(item, sec)
                            : !IsChartGlanceNoiseItem(item, null)))
            .ToList();

        var filledCount = specialtyFilled.Count;
        var itemCount = specialtyItems.Count > 0
            ? specialtyItems.Count(i => !skippedCodes.Contains(i.Code))
            : filledCount;

        var chartSections = (form?.Sections ?? [])
            .OrderBy(s => s.SortOrder)
            .Select(sec =>
            {
                if (IsChartGlanceNoiseSection(sec)) return null;
                var codes = items
                    .Where(i => i.SectionId == sec.Id && !IsChartGlanceNoiseItem(i, sec))
                    .Select(i => i.Code)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                var rows = specialtyFilled
                    .Where(a => codes.Contains(a.ItemCode))
                    .Select(a => MapChartFilledAnswer(a, itemsByCode))
                    .ToList();
                return rows.Count == 0 ? null : new ClinicalChartSectionDto(sec.Code, sec.Title, rows);
            })
            .Where(s => s is not null)
            .Cast<ClinicalChartSectionDto>()
            .ToList();

        if (chartSections.Count == 0 && specialtyFilled.Count > 0)
        {
            chartSections.Add(new ClinicalChartSectionDto(
                "_",
                "یافته‌های تخصصی",
                specialtyFilled.Select(a => MapChartFilledAnswer(a, itemsByCode)).ToList()));
        }

        return new ClinicalChartSummaryDto(
            r.Id,
            r.FormId,
            form?.Title ?? r.FormCode,
            r.FormCode,
            r.AuthorUserId ?? Guid.Empty,
            r.Status.ToString(),
            r.SubmittedAt,
            filledCount,
            itemCount,
            chartSections);
    }

    private static ClinicalChartFilledAnswerDto MapChartFilledAnswer(
        FormAnswer a, IReadOnlyDictionary<string, FormItem> itemsByCode)
    {
        itemsByCode.TryGetValue(a.ItemCode, out var item);
        var isRed = IsChartRedFlag(item, a);
        var hasNotes = HasChartNotes(item, a);
        // هم‌معنی پیش‌پذیرش: بله / توضیح / پرچم قرمز / گزینهٔ مثبت select (سابقه دارد)
        var isSpecial = isRed || hasNotes
                        || (item?.InputType == "yn_unk"
                            && string.Equals(a.ValueCode, "yes", StringComparison.OrdinalIgnoreCase))
                        || IsAffirmativeSelectRaw(item?.InputType, a.ValueRaw);
        return new ClinicalChartFilledAnswerDto(
            a.ItemCode,
            item?.LabelFa ?? a.ItemCode,
            a.ValueCode,
            a.ValueRaw,
            a.Notes,
            isRed,
            hasNotes,
            isSpecial);
    }

    /// <summary>
    /// گزینهٔ مثبت فارسی select مثل «سابقه دارد» / «مصرف دارد» / «دارد» —
    /// «ندارد» منفی است و special نمی‌شود.
    /// </summary>
    internal static bool IsAffirmativeSelectRaw(string? inputType, string? valueRaw)
    {
        if (!string.Equals(inputType, "select", StringComparison.OrdinalIgnoreCase))
            return false;
        var t = (valueRaw ?? "").Trim();
        if (t.Length == 0) return false;
        if (t.Contains("ندارد", StringComparison.Ordinal)) return false;
        return t.Contains("دارد", StringComparison.Ordinal);
    }

    /// <summary>بخش هدر/دموگرافیک ویزیت — در نگاه سریع chart نمی‌آید.</summary>
    internal static bool IsChartGlanceNoiseSection(FormSection section)
    {
        var code = section.Code ?? "";
        var title = Regex.Replace(section.Title ?? "", @"\s+", " ").Trim();
        if (Regex.IsMatch(code, @"demo|header|meta|identity", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return true;
        return Regex.IsMatch(title, @"مشخصات\s*مراجعه|دموگرافیک|اطلاعات\s*هویتی|هویت\s*بیمار");
    }

    /// <summary>فیلد عمومی/متا — در خلاصه تخصصی chart نویز است.</summary>
    internal static bool IsChartGlanceNoiseItem(FormItem item, FormSection? section)
    {
        if (section is not null && IsChartGlanceNoiseSection(section)) return true;

        var pref = (item.PrefillFromPatient ?? "").Trim().ToLowerInvariant();
        if (pref is "fullname" or "full_name" or "firstname" or "first_name" or "lastname" or "last_name"
            or "nationalid" or "national_id" or "phone" or "mobile"
            or "gender" or "maritalstatus" or "marital_status"
            or "birthdate" or "birth_date" or "age"
            or "patientid" or "id" or "serverid" or "recordid"
            or "today" or "todayiso" or "formdate"
            or "doctor" or "doctorname" or "actinguser" or "reporter"
            or "clinic" or "clinicname" or "center")
            return true;

        var code = item.Code ?? "";
        if (Regex.IsMatch(code,
                @"fullname|recordid|personnel|visitdate|formdate|birthdate|_age$|_age_|gender|marital|nationalid|reporter|physician|doctor|clinic|center|facility",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return true;

        var label = Regex.Replace(item.LabelFa ?? "", @"\s+", " ").Trim();
        if (Regex.IsMatch(label,
                @"نام\s*(و\s*)?نام\s*خانوادگی|نام کامل|^جنس$|وضعیت\s*تأهل|^سن(\s*\(سال\))?$|تاریخ\s*تولد|شناسه\s*پرونده|شماره\s*پرونده|کد\s*پرونده|تاریخ\s*(مراجعه|انجام|گزارش|ثبت)|شماره\s*پرسنلی|کد\s*پرسنلی|پزشک\s*(گزارش|معالج|انجام)|گزارش‌?کننده|مرکز\s*(انجام|گزارش)|نام\s*مرکز"))
            return true;

        if (string.IsNullOrWhiteSpace(item.CodingJson) || item.CodingJson == "{}") return false;
        try
        {
            using var doc = JsonDocument.Parse(item.CodingJson);
            if (doc.RootElement.TryGetProperty("conceptKind", out var kind)
                && string.Equals(kind.GetString(), "demographics", StringComparison.OrdinalIgnoreCase))
                return true;
            if (doc.RootElement.TryGetProperty("aiTags", out var tags) && tags.ValueKind == JsonValueKind.Array)
            {
                foreach (var t in tags.EnumerateArray())
                {
                    var s = t.GetString() ?? "";
                    if (Regex.IsMatch(s, @"^(demographics|fullname|recordid|serverid|patientid|age|formdate)$",
                            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                        return true;
                }
            }
        }
        catch (JsonException)
        {
            // Coding خراب — فقط code/label
        }
        return false;
    }

    private static bool HasChartNotes(FormItem? item, FormAnswer a)
    {
        if (string.IsNullOrWhiteSpace(a.Notes)) return false;
        if (item?.InputType == "yn_unk"
            && !string.Equals(a.ValueCode, "yes", StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }

    private static bool IsChartRedFlag(FormItem? item, FormAnswer a)
    {
        if (item is null) return false;
        if (!string.Equals(a.ValueCode, "yes", StringComparison.OrdinalIgnoreCase)) return false;
        if (string.IsNullOrWhiteSpace(item.CodingJson) || item.CodingJson == "{}") return false;
        try
        {
            using var doc = JsonDocument.Parse(item.CodingJson);
            if (doc.RootElement.TryGetProperty("redFlagOnYes", out var flag)
                && flag.ValueKind is JsonValueKind.True)
                return true;
            if (doc.RootElement.TryGetProperty("aiTags", out var tags) && tags.ValueKind == JsonValueKind.Array)
            {
                foreach (var t in tags.EnumerateArray())
                {
                    if (string.Equals(t.GetString(), "red_flag", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static PatientDto Map(Patient p, DateOnly? scheduledVisitDate = null)
    {
        var person = p.Person;
        return new(
            p.Id, person.FirstName, person.LastName, PersonName.Display(person.FirstName, person.LastName),
            person.NationalId ?? "", person.Mobile, person.BirthDate, AgeCalculator.FromBirthDate(person.BirthDate), person.Gender,
            MaritalStatusNormalizer.Normalize(p.MaritalStatus) ?? p.MaritalStatus,
            p.IntakeCompleted, p.AssignedPathwayTitle, p.OwnerUserId, p.Description,
            p.HomeLat, p.HomeLon, p.HomeAddress, p.HomePlaque, p.HomeUnit, p.HomePostalCode,
            // تکمیل intake یعنی intro دیگر معنا ندارد — برای دادهٔ قدیمی بدون ستون
            p.JourneyIntroSeen || p.IntakeCompleted,
            person.FatherName,
            scheduledVisitDate,
            p.QrToken);
    }

    private static bool IsProfileComplete(Person person)
    {
        // حداقل هویت برای فرد جدید قبل از استفاده از پنل
        if (string.IsNullOrWhiteSpace(person.FirstName) || person.FirstName.Trim().Length < 2) return false;
        if (string.IsNullOrWhiteSpace(person.LastName) || person.LastName.Trim().Length < 2) return false;
        if (string.IsNullOrWhiteSpace(IranNationalId.Normalize(person.NationalId ?? ""))) return false;
        if (person.BirthDate is null) return false;
        return true;
    }

    private static string MaskMobile(string mobile)
    {
        var m = IranMobile.Normalize(mobile);
        if (m.Length < 8) return "***";
        return m[..4] + "***" + m[^4..];
    }
}