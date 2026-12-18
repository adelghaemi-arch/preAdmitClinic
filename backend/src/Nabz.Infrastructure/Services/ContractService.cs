/*
 File: backend/src/Nabz.Infrastructure/Services/ContractService.cs
 Description: قرارداد (ایجاد/ویرایش پایه)، اعضا، قیف onboarding + formStatus + PDF پرسشنامه submitted
 Parent Dependencies: IContractRepository, IFormRepository, IPatientRepository, ISmsSender, AuthOptions
 */

using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nabz.Application.Abstractions;
using Nabz.Application.Brand;
using Nabz.Application.Common;
using Nabz.Application.Identity;
using Nabz.Application.Integrations;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Application.Options;
using Nabz.Application.Sms;
using Nabz.Domain.Entities;
using Nabz.Domain.Enums;

namespace Nabz.Infrastructure.Services;

public sealed class ContractService(
    IContractRepository contracts,
    IPathwayCatalogRepository pathwayCatalog,
    IPatientRepository patients,
    IUserRepository users,
    IPersonRepository persons,
    IClinicRepository clinics,
    IFormRepository forms,
    ISmsCampaignTemplateRepository smsTemplates,
    IHisInsuranceRepository hisInsurances,
    IHisValueMapResolver hisValueMaps,
    IHisPatientStagingRepository hisPatients,
    IHisInsuranceSource hisSource,
    IFileStorage files,
    IUnitOfWork uow,
    ISmsSender sms,
    IOptions<AuthOptions> authOptions,
    IOptions<KavenegarOptions> kavenegarOptions,
    IOptions<FrontendUrlsOptions> frontendUrls,
    ILogger<ContractService> logger) : IContractService
{
    public async Task<ContractDto> CreateAsync(Guid clinicId, CreateContractRequest request, CancellationToken ct = default)
    {
        var code = string.IsNullOrWhiteSpace(request.Code)
            ? $"C-{DateTime.UtcNow:yyyyMMddHHmmss}"
            : request.Code!.Trim();
        // بدون قانون، همه اعضا همین مسیر اصلی را می‌گیرند
        var defaultPkg = string.IsNullOrWhiteSpace(request.DefaultPathwayCode)
            ? HealthPathwayTitles.DefaultCode
            : request.DefaultPathwayCode!.Trim();
        var entity = new CorporateContract
        {
            ClinicId = clinicId,
            Code = code,
            Title = request.Title.Trim(),
            OrganizationName = request.OrganizationName.Trim(),
            DefaultPathwayCode = defaultPkg,
            Status = ContractStatus.Active
        };
        // مسیر A: پیوند اختیاری با ExternalId — بدون پیوند هم مجاز است
        if (!string.IsNullOrWhiteSpace(request.HisInsuranceExternalId))
            await ApplyHisInsuranceLinkAsync(entity, request.HisInsuranceExternalId, ct);
        await contracts.AddAsync(entity, ct);
        await uow.SaveChangesAsync(ct);
        return Map(entity);
    }

    public async Task<ContractDto> UpdateAsync(Guid contractId, UpdateContractRequest request, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        var title = (request.Title ?? "").Trim();
        var org = (request.OrganizationName ?? "").Trim();
        // همان حداقل طول ایجاد؛ Code تغییرپذیر نیست
        if (title.Length < 3)
            throw new InvalidOperationException("عنوان قرارداد باید حداقل ۳ نویسه باشد.");
        if (org.Length < 2)
            throw new InvalidOperationException("نام سازمان را وارد کنید.");
        contract.Title = title;
        contract.OrganizationName = org;
        if (!string.IsNullOrWhiteSpace(request.DefaultPathwayCode))
            contract.DefaultPathwayCode = request.DefaultPathwayCode.Trim();
        // HisInsuranceExternalId == null → دست نزن؛ "" → قطع پیوند؛ مقدار → ست/عوض
        if (request.HisInsuranceExternalId is not null)
            await ApplyHisInsuranceLinkAsync(contract, request.HisInsuranceExternalId, ct);
        contract.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return Map(contract);
    }

    public async Task<ContractDto> LinkHisInsuranceAsync(Guid contractId, string? hisInsuranceExternalId, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        await ApplyHisInsuranceLinkAsync(contract, hisInsuranceExternalId, ct);
        contract.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return Map(contract);
    }

    public async Task<HisPatientSyncResult> SyncMembersFromHisInsuranceAsync(Guid contractId, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, includeMembers: true, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        // تا پیوند بیمه HIS نباشد هیچ pull بیمارستانی مجاز نیست
        if (string.IsNullOrWhiteSpace(contract.HisInsuranceExternalId))
            throw new InvalidOperationException("اول قرارداد را به بیمه بیمارستان وصل کنید.");

        var insuranceExt = contract.HisInsuranceExternalId.Trim();
        var rows = await hisSource.FetchPatientsByInsuranceAsync(
            contract.ClinicId, insuranceExt, sinceUtc: null, ct);

        var upserted = 0;
        var matched = 0;
        var unmatched = 0;
        var inactive = 0;
        var skipped = 0;
        var dtos = new List<HisPatientStagingDto>();

        foreach (var r in rows)
        {
            if (r.IsDeleted)
            {
                skipped++;
                continue;
            }

            var externalId = (r.ExternalId ?? "").Trim();
            if (externalId.Length == 0)
            {
                skipped++;
                continue;
            }

            var staging = await hisPatients.GetByClinicAndExternalIdAsync(contract.ClinicId, externalId, ct);
            if (staging is null)
            {
                staging = new HisPatientStaging
                {
                    ClinicId = contract.ClinicId,
                    ExternalId = externalId,
                    HisInsuranceExternalId = insuranceExt
                };
                await hisPatients.AddAsync(staging, ct);
            }

            staging.HisInsuranceExternalId = insuranceExt;
            staging.FirstName = (r.FirstName ?? "").Trim();
            staging.LastName = (r.LastName ?? "").Trim();
            // کلید تطبیق همیشه کانونیکال؛ نمایش خام در PhoneRaw/GenderRaw جداست
            var nidNorm = IranNationalId.Normalize(r.NationalId);
            staging.NationalId = nidNorm.Length == 0 ? null : nidNorm;
            staging.PhoneRaw = string.IsNullOrWhiteSpace(r.Phone) ? null : r.Phone.Trim();
            staging.GenderRaw = string.IsNullOrWhiteSpace(r.GenderRaw) ? null : r.GenderRaw.Trim();
            staging.BirthDateJalali = string.IsNullOrWhiteSpace(r.BirthDateJalali) ? null : r.BirthDateJalali.Trim();
            staging.BirthDateGregorianRaw = r.BirthDateGregorian;
            staging.FatherName = string.IsNullOrWhiteSpace(r.FatherName) ? null : r.FatherName.Trim();
            staging.MaritalStatus = string.IsNullOrWhiteSpace(r.MaritalStatus) ? null : r.MaritalStatus.Trim();
            staging.Department = string.IsNullOrWhiteSpace(r.Department) ? null : r.Department.Trim();
            staging.JobCategory = string.IsNullOrWhiteSpace(r.JobCategory) ? null : r.JobCategory.Trim();
            staging.PersonnelCode = string.IsNullOrWhiteSpace(r.PersonnelCode) ? null : r.PersonnelCode.Trim();
            staging.IsActive = r.IsActive;
            staging.BirthDate = ResolveHisBirthDate(r.BirthDateGregorian, r.BirthDateJalali);
            // همهٔ مفاهیم انتخابی از جدول مپینگ عمومی resolve می‌شوند
            staging.GenderNabz = await hisValueMaps.ResolveNabzAsync(
                contract.ClinicId, HisValueMapDomains.Gender, r.GenderRaw, ct);
            staging.MaritalStatusNabz = await hisValueMaps.ResolveNabzAsync(
                contract.ClinicId, HisValueMapDomains.MaritalStatus, r.MaritalStatus, ct);
            staging.JobCategoryNabz = await hisValueMaps.ResolveNabzAsync(
                contract.ClinicId, HisValueMapDomains.JobCategory, r.JobCategory, ct);
            staging.DepartmentNabz = await hisValueMaps.ResolveNabzAsync(
                contract.ClinicId, HisValueMapDomains.Department, r.Department, ct);
            staging.LastSyncedAt = DateTime.UtcNow;
            staging.UpdatedAt = DateTime.UtcNow;

            await RefreshStagingMatchAsync(contract, staging, ct);
            upserted++;
            if (!staging.IsActive) inactive++;
            else if (staging.MatchStatus is HisPatientMatchStatus.MatchedMember or HisPatientMatchStatus.MatchedPerson)
                matched++;
            else
                unmatched++;

            dtos.Add(MapStagingDto(staging));
        }

        await uow.SaveChangesAsync(ct);
        return new HisPatientSyncResult(upserted, matched, unmatched, inactive, skipped, dtos);
    }

    public async Task<IReadOnlyList<HisPatientStagingDto>> ListHisPatientsAsync(Guid contractId, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        if (string.IsNullOrWhiteSpace(contract.HisInsuranceExternalId))
            return [];
        var rows = await hisPatients.ListByClinicAndInsuranceAsync(
            contract.ClinicId, contract.HisInsuranceExternalId, ct);
        return rows.Select(MapStagingDto).ToList();
    }

    public async Task<HisReconciliationDto> GetHisReconciliationAsync(Guid contractId, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, includeMembers: true, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        if (string.IsNullOrWhiteSpace(contract.HisInsuranceExternalId))
            return new HisReconciliationDto(0, 0, 0, 0, [], [], [], []);

        var insuranceExt = contract.HisInsuranceExternalId.Trim();
        var stagingRows = await hisPatients.ListByClinicAndInsuranceAsync(
            contract.ClinicId, insuranceExt, ct);

        var membersByNid = new Dictionary<string, ContractMember>(StringComparer.Ordinal);
        foreach (var m in contract.Members)
        {
            var nid = IranNationalId.Normalize(m.Person.NationalId);
            if (IranNationalId.IsValid(nid) && !membersByNid.ContainsKey(nid))
                membersByNid[nid] = m;
        }

        var matched = new List<HisReconMatchedRow>();
        var hisOnly = new List<HisReconStagingRow>();
        var invalid = new List<HisReconStagingRow>();
        var stagingNids = new HashSet<string>(StringComparer.Ordinal);

        foreach (var s in stagingRows)
        {
            var dto = MapStagingDto(s);
            var nid = IranNationalId.Normalize(s.NationalId);
            if (!IranNationalId.IsValid(nid)
                || s.MatchStatus == HisPatientMatchStatus.NationalIdInvalid)
            {
                invalid.Add(ToReconStagingRow(dto));
                continue;
            }

            stagingNids.Add(nid);
            if (membersByNid.TryGetValue(nid, out var member))
            {
                matched.Add(new HisReconMatchedRow(
                    s.Id, member.Id, nid, s.FirstName, s.LastName,
                    s.DiscrepancyJson, dto.IsApplyReady, dto.MissingFields));
            }
            else
            {
                // Unmatched یا MatchedPerson خارج رستر قرارداد → HisOnly
                hisOnly.Add(ToReconStagingRow(dto));
            }
        }

        var rosterOnly = new List<HisReconRosterOnlyRow>();
        foreach (var (nid, member) in membersByNid)
        {
            if (stagingNids.Contains(nid)) continue;
            rosterOnly.Add(new HisReconRosterOnlyRow(
                member.Id, nid, member.Person.FirstName, member.Person.LastName));
        }

        return new HisReconciliationDto(
            matched.Count, hisOnly.Count, rosterOnly.Count, invalid.Count,
            matched, hisOnly, rosterOnly, invalid);
    }

    public async Task<HisPatientApplyResult> ApplyHisPatientsAsync(
        Guid contractId, IReadOnlyList<Guid> stagingIds, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, includeMembers: true, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        if (string.IsNullOrWhiteSpace(contract.HisInsuranceExternalId))
            throw new InvalidOperationException("اول قرارداد را به بیمه بیمارستان وصل کنید.");

        var insuranceExt = contract.HisInsuranceExternalId.Trim();
        // فقط Enrich عضو موجود — ساخت عضو از HIS ممنوع (فایل‌اول)
        var membersByNid = new Dictionary<string, ContractMember>(StringComparer.Ordinal);
        foreach (var m in contract.Members)
        {
            var key = IranNationalId.Normalize(m.Person.NationalId);
            if (IranNationalId.IsValid(key) && !membersByNid.ContainsKey(key))
                membersByNid[key] = m;
        }

        var applied = 0;
        var rejected = 0;
        var results = new List<HisPatientApplyRowResult>();

        foreach (var id in stagingIds.Distinct())
        {
            var staging = await hisPatients.GetByIdAsync(id, ct);
            if (staging is null || staging.ClinicId != contract.ClinicId
                || staging.HisInsuranceExternalId != insuranceExt)
            {
                rejected++;
                results.Add(new HisPatientApplyRowResult(id, "", "rejected", "ردیف staging یافت نشد.", null));
                continue;
            }

            if (!staging.IsActive)
            {
                rejected++;
                results.Add(new HisPatientApplyRowResult(id, staging.NationalId ?? "", "rejected", "بیمار در HIS غیرفعال است.", null));
                continue;
            }

            var merged = MergeStagingWithMatchedPerson(staging);
            var nid = IranNationalId.Normalize(merged.NationalId);
            if (!IranNationalId.IsValid(nid))
            {
                rejected++;
                results.Add(new HisPatientApplyRowResult(id, nid, "rejected", "کدملی نامعتبر است.", null));
                continue;
            }

            if (!membersByNid.TryGetValue(nid, out var member))
            {
                rejected++;
                results.Add(new HisPatientApplyRowResult(
                    id, nid, "rejected",
                    "عضو در رستر نیست؛ از فایل اکسل یا افزودن دستی استفاده کنید.", null));
                continue;
            }

            var missing = RosterCompleteness.MissingFields(
                merged.FirstName, merged.LastName, merged.NationalId, merged.Mobile, merged.Gender);
            if (missing.Count > 0)
            {
                rejected++;
                results.Add(new HisPatientApplyRowResult(
                    id, nid, "rejected",
                    "داده ناقص است: " + string.Join("، ", missing), null));
                continue;
            }

            var phone = IranMobile.Normalize(merged.Mobile);
            var gender = (merged.Gender ?? "").Trim();
            var father = string.IsNullOrWhiteSpace(staging.FatherName) ? null : staging.FatherName.Trim();

            // ScheduledVisitDate از ReceptionDate HIS نوشته نمی‌شود
            PersonEnsureHelper.ApplyRosterToPerson(member.Person, new PersonEnsureHelper.IdentityInput(
                phone, nid, merged.FirstName, merged.LastName, gender, staging.BirthDate, father));
            // فقط مقدار مپ‌شدهٔ غیرخالی؛ Source اکسل حفظ می‌شود
            if (!string.IsNullOrWhiteSpace(staging.MaritalStatusNabz))
                member.MaritalStatus = staging.MaritalStatusNabz;
            if (!string.IsNullOrWhiteSpace(staging.DepartmentNabz))
                member.Department = staging.DepartmentNabz;
            if (!string.IsNullOrWhiteSpace(staging.JobCategoryNabz))
                member.JobCategory = staging.JobCategoryNabz;
            if (!string.IsNullOrWhiteSpace(staging.PersonnelCode))
                member.PersonnelCode = staging.PersonnelCode;
            if (IranMobile.IsValid(phone))
                member.IntroducedMobile = phone;
            member.UpdatedAt = DateTime.UtcNow;

            staging.MatchedContractMemberId = member.Id;
            staging.MatchedPersonId = member.PersonId;
            staging.MatchStatus = HisPatientMatchStatus.MatchedMember;
            staging.AppliedAt = DateTime.UtcNow;
            staging.UpdatedAt = DateTime.UtcNow;
            await RefreshStagingMatchAsync(contract, staging, ct);

            applied++;
            results.Add(new HisPatientApplyRowResult(id, nid, "updated", null, member.Id));
        }

        await uow.SaveChangesAsync(ct);
        return new HisPatientApplyResult(applied, rejected, results);
    }

    private static HisReconStagingRow ToReconStagingRow(HisPatientStagingDto dto)
        => new(dto.Id, dto.NationalId, dto.FirstName, dto.LastName, dto.PhoneRaw, dto.GenderNabz,
            dto.MatchStatus, dto.IsApplyReady, dto.MissingFields);

    public async Task<ContractDto> SetStatusAsync(Guid contractId, bool isActive, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        if (isActive)
        {
            // فعال‌سازی فقط از Inactive یا Draft
            if (contract.Status is not (ContractStatus.Inactive or ContractStatus.Draft))
                throw new InvalidOperationException(
                    contract.Status == ContractStatus.Active
                        ? "این قرارداد هم‌اکنون فعال است."
                        : "فقط قراردادهای پیش‌نویس یا غیرفعال را می‌توان فعال کرد.");
            contract.Status = ContractStatus.Active;
        }
        else
        {
            // غیرفعال فقط از Active → Completed دست نخورده می‌ماند
            if (contract.Status != ContractStatus.Active)
                throw new InvalidOperationException(
                    contract.Status == ContractStatus.Inactive
                        ? "این قرارداد هم‌اکنون غیرفعال است."
                        : "فقط قرارداد فعال را می‌توان غیرفعال کرد.");
            contract.Status = ContractStatus.Inactive;
        }
        contract.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return Map(contract);
    }

    public async Task UpdateSupervisorAsync(Guid contractId, UpdateSupervisorRequest request, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        var first = (request.FirstName ?? "").Trim();
        var last = (request.LastName ?? "").Trim();
        if (first.Length < 2 || last.Length < 2)
            throw new InvalidOperationException("نام و نام‌خانوادگی ناظر را وارد کنید.");
        var supPhone = IranMobile.Normalize(request.Phone);
        if (!IranMobile.IsValid(supPhone))
            throw new InvalidOperationException("شماره موبایل ناظر نامعتبر است.");
        // کدملی ناظر اجباری است (UC-ADM-02) — بدون آن Person مبهم می‌شود
        if (string.IsNullOrWhiteSpace(request.NationalId))
            throw new InvalidOperationException("کدملی ناظر الزامی است.");
        var supNid = IranNationalId.Normalize(request.NationalId);
        if (!IranNationalId.IsValid(supNid))
            throw new InvalidOperationException("کدملی ناظر نامعتبر است.");
        var supPerson = await PersonEnsureHelper.EnsurePersonAsync(persons, new PersonEnsureHelper.IdentityInput(
            supPhone, supNid, first, last, null, null), ct);

        // PersonId از ابتدا ست شود؛ Guid.Empty + بعداً Person nav → DbUpdateConcurrencyException (۰ ردیف)
        if (contract.Supervisor is null)
        {
            contract.Supervisor = new ContractSupervisor
            {
                ContractId = contract.Id,
                PersonId = supPerson.Id,
                Title = request.Title,
                CanSendReminders = request.CanSendReminders,
                IsActive = true,
                AssignedAt = DateTime.UtcNow,
            };
        }
        else
        {
            // فقط FK؛ navigation لودشده را دست نزن تا EF UPDATE اشتباه روی Person نزند
            contract.Supervisor.PersonId = supPerson.Id;
            contract.Supervisor.Title = request.Title;
            contract.Supervisor.CanSendReminders = request.CanSendReminders;
            contract.Supervisor.IsActive = true;
            contract.Supervisor.AssignedAt = DateTime.UtcNow;
            contract.Supervisor.UpdatedAt = DateTime.UtcNow;
        }
        contract.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
    }

    public async Task<ImportMembersResult> ImportMembersAsync(Guid contractId, IReadOnlyList<ImportMemberRequest> members, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, includeMembers: true, ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        var existingNids = new HashSet<string>(
            contract.Members
                .Where(x => !string.IsNullOrWhiteSpace(x.Person.NationalId))
                .Select(x => IranNationalId.Normalize(x.Person.NationalId!)),
            StringComparer.Ordinal);
        var results = new List<ImportMemberRowResult>();
        var imported = 0;
        var duplicates = 0;
        var rejected = 0;

        foreach (var m in members)
        {
            var first = (m.FirstName ?? "").Trim();
            var last = (m.LastName ?? "").Trim();
            if (IranNationalId.LooksLikeScientificNotation(m.NationalId) ||
                IranNationalId.LooksLikeScientificNotation(m.Phone))
            {
                rejected++;
                results.Add(new ImportMemberRowResult(first, last, m.NationalId ?? "", "rejected", "کدملی/موبایل شبیه نماد علمی اکسل است."));
                continue;
            }
            var nid = IranNationalId.Normalize(m.NationalId);
            var phone = IranMobile.Normalize(m.Phone);
            // ایمپورت دستی/اکسل: مترادف فارسی؛ مسیر HIS قبلاً از مپینگ Resolve شده
            var gender = NormalizeImportGender(m.Gender);

            if (first.Length < 2)
            {
                rejected++;
                results.Add(new ImportMemberRowResult(first, last, nid, "rejected", "نام الزامی است."));
                continue;
            }
            if (last.Length < 2)
            {
                rejected++;
                results.Add(new ImportMemberRowResult(first, last, nid, "rejected", "نام‌خانوادگی الزامی است."));
                continue;
            }
            if (!IranNationalId.IsValid(nid))
            {
                rejected++;
                results.Add(new ImportMemberRowResult(first, last, nid, "rejected", "کدملی نامعتبر است."));
                continue;
            }
            if (!IranMobile.IsValid(phone))
            {
                rejected++;
                results.Add(new ImportMemberRowResult(first, last, nid, "rejected", "شماره موبایل نامعتبر است."));
                continue;
            }
            if (gender is not ("مرد" or "زن"))
            {
                rejected++;
                // برای HIS: مقدار خام باید در HisExternalValueMap (gender) به مرد/زن ست شود
                results.Add(new ImportMemberRowResult(first, last, nid, "rejected",
                    $"جنسیت «{m.Gender}» به کد نبض مپ نشده است."));
                continue;
            }
            if (existingNids.Contains(nid))
            {
                duplicates++;
                results.Add(new ImportMemberRowResult(first, last, nid, "duplicate", "کدملی قبلاً در قرارداد ثبت شده است."));
                continue;
            }

            // تاهل اختیاری: کاتالوگ ۴تایی؛ مطلقه/بیوه → ازدواج‌کرده؛ ناشناخته → null بدون رد ردیف
            var marital = MaritalStatusNormalizer.Normalize(m.MaritalStatus);

            // سلامتجوی تکراری: فقط عضو قرارداد + لینک؛ Patient جدید ساخته نمی‌شود
            var existingPatient = await patients.GetByNationalIdAsync(nid, contract.ClinicId, ct);

            var father = string.IsNullOrWhiteSpace(m.FatherName) ? null : m.FatherName.Trim();
            var person = await PersonEnsureHelper.EnsurePersonAsync(persons, new PersonEnsureHelper.IdentityInput(
                phone, nid, first, last, gender, m.BirthDate, father), ct);

            var member = new ContractMember
            {
                ContractId = contractId,
                PersonId = person.Id,
                Person = person,
                InviteToken = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(),
                MaritalStatus = marital,
                Department = string.IsNullOrWhiteSpace(m.Department) ? null : m.Department.Trim(),
                JobCategory = string.IsNullOrWhiteSpace(m.JobCategory) ? null : m.JobCategory.Trim(),
                PersonnelCode = string.IsNullOrWhiteSpace(m.PersonnelCode) ? null : m.PersonnelCode.Trim(),
                // اکسل از FE با Source=excel می‌آید؛ دستی/ناشناخته → manual
                Source = NormalizeMemberSource(m.Source),
                OnboardingStage = OnboardingStage.NotSent,
                LinkedPatientId = existingPatient?.Id,
                // شماره معرفی رستر — برای بنر mismatch بعد از تغییر Person.Mobile
                IntroducedMobile = phone,
                ScheduledVisitDate = m.ScheduledVisitDate,
                // اکسل با تاریخ → pinned؛ ScheduledVisitDate از HIS نوشته نمی‌شود
                AppointmentStatus = m.ScheduledVisitDate is null
                    ? ContractAppointmentStatuses.Unscheduled
                    : ContractAppointmentStatuses.Pinned
            };
            // گروه فقط اگر کد مسیر معتبر باشد → override؛ برچسب آزاد نادیده
            if (!TryApplyPathwayCodeFromGroup(contract, member, m.PathwayCodeOrGroup))
                ApplyPathwayRules(contract, member);
            if (existingPatient is not null)
            {
                existingPatient.AssignedPathwayCode = member.AssignedPathwayCode;
                existingPatient.AssignedPathwayTitle = member.AssignedPathwayTitle;
                existingPatient.LinkedContractMemberId = member.Id;
                existingPatient.UpdatedAt = DateTime.UtcNow;
            }
            await contracts.AddMemberAsync(member, ct);
            existingNids.Add(nid);
            imported++;
            results.Add(existingPatient is not null
                ? new ImportMemberRowResult(first, last, nid, "linked", "پرونده موجود — فقط به قرارداد وصل شد.")
                : new ImportMemberRowResult(first, last, nid, "imported", null));
        }

        await uow.SaveChangesAsync(ct);
        return new ImportMembersResult(imported, duplicates, rejected, results);
    }

    public async Task<ContractMemberDto> UpdateMemberAsync(Guid memberId, ImportMemberRequest request, CancellationToken ct = default)
    {
        var member = await contracts.GetMemberByIdAsync(memberId, ct)
            ?? throw new InvalidOperationException("عضو یافت نشد.");
        var contract = await contracts.GetByIdAsync(member.ContractId, includeMembers: true, ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");

        var first = (request.FirstName ?? "").Trim();
        var last = (request.LastName ?? "").Trim();
        var nid = IranNationalId.Normalize(request.NationalId);
        var phone = IranMobile.Normalize(request.Phone);
        var gender = NormalizeImportGender(request.Gender);
        var father = string.IsNullOrWhiteSpace(request.FatherName) ? null : request.FatherName.Trim();

        if (first.Length < 2) throw new InvalidOperationException("نام الزامی است.");
        if (last.Length < 2) throw new InvalidOperationException("نام‌خانوادگی الزامی است.");
        if (!IranNationalId.IsValid(nid)) throw new InvalidOperationException("کدملی نامعتبر است.");
        if (!IranMobile.IsValid(phone)) throw new InvalidOperationException("شماره موبایل نامعتبر است.");
        if (gender is not ("مرد" or "زن")) throw new InvalidOperationException("جنسیت باید مرد یا زن باشد.");

        // یکتایی کدملی داخل همان قرارداد (به‌جز خود ردیف)
        if (contract.Members.Any(x => x.Id != memberId && x.Person.NationalId == nid))
            throw new InvalidOperationException("کدملی قبلاً در این قرارداد ثبت شده است.");

        // عضو لینک‌شده به پرونده نباید PersonId عوض کند؛ وگرنه SyncLinkedPatient می‌شکند
        if (member.LinkedPatientId is not null)
        {
            var other = await persons.GetByNationalIdAsync(nid, ct);
            if (other is not null && other.Id != member.PersonId)
                throw new InvalidOperationException("کدملی متعلق به شخص دیگری است؛ برای عضو پذیرفته‌شده قابل اعمال نیست.");
            PersonEnsureHelper.ApplyRosterToPerson(member.Person, new PersonEnsureHelper.IdentityInput(
                phone, nid, first, last, gender, request.BirthDate, father));
        }
        else
        {
            var person = await PersonEnsureHelper.EnsurePersonAsync(persons, new PersonEnsureHelper.IdentityInput(
                phone, nid, first, last, gender, request.BirthDate, father), ct);
            member.PersonId = person.Id;
            member.Person = person;
        }
        member.MaritalStatus = MaritalStatusNormalizer.Normalize(request.MaritalStatus);
        member.Department = string.IsNullOrWhiteSpace(request.Department) ? null : request.Department.Trim();
        member.JobCategory = string.IsNullOrWhiteSpace(request.JobCategory) ? null : request.JobCategory.Trim();
        member.PersonnelCode = string.IsNullOrWhiteSpace(request.PersonnelCode) ? null : request.PersonnelCode.Trim();
        // ویرایش ادمین شماره معرفی را هم هم‌تراز می‌کند
        member.IntroducedMobile = phone;
        member.ScheduledVisitDate = request.ScheduledVisitDate;
        if (request.ScheduledVisitDate is null)
            member.AppointmentStatus = ContractAppointmentStatuses.Unscheduled;
        else if (member.AppointmentStatus == ContractAppointmentStatuses.Unscheduled)
            member.AppointmentStatus = ContractAppointmentStatuses.Pinned;
        member.UpdatedAt = DateTime.UtcNow;

        // گروه=کد مسیر → override؛ وگرنه قبل از پذیرش بازمحاسبه قواعد
        if (TryApplyPathwayCodeFromGroup(contract, member, request.PathwayCodeOrGroup))
        {
            /* مسیر دستی از کد ست شد */
        }
        else if (!member.ManualPathwayOverride && member.LinkedPatientId is null)
            ApplyPathwayRules(contract, member);

        await SyncLinkedPatientFromMemberAsync(member, ct);
        await uow.SaveChangesAsync(ct);
        return MapMember(member);
    }

    public async Task DeleteMemberAsync(Guid memberId, CancellationToken ct = default)
    {
        var member = await contracts.GetMemberByIdAsync(memberId, ct)
            ?? throw new InvalidOperationException("عضو یافت نشد.");

        // حذف فقط قبل از ورود به پیش‌پذیرش (لینک/لاگین/فرم/پذیرش کلینیک)
        var formStatus = ResolveFormStatus(member);
        if (member.LinkedPatientId is not null
            || member.OnboardingStage is not (OnboardingStage.NotSent or OnboardingStage.SmsSent)
            || formStatus is "Draft" or "Submitted")
        {
            throw new InvalidOperationException("حذف فقط قبل از ورود به پیش‌پذیرش مجاز است.");
        }

        contracts.RemoveMember(member);
        await uow.SaveChangesAsync(ct);
    }

    public async Task UpdateMemberOnboardingAsync(Guid memberId, UpdateOnboardingRequest request, CancellationToken ct = default)
    {
        var member = await contracts.GetMemberByIdAsync(memberId, ct)
            ?? throw new InvalidOperationException("عضو یافت نشد.");
        member.OnboardingStage = request.Stage;
        if (request.ProgressPct.HasValue) member.ProfileProgressPct = request.ProgressPct.Value;
        member.AbandonedAtStep = request.AbandonedAtStep;
        member.LastActivityAt = DateTime.UtcNow;
        if (request.Stage == OnboardingStage.LinkOpened && member.LinkOpenedAt is null)
            member.LinkOpenedAt = DateTime.UtcNow;
        if (request.Stage == OnboardingStage.LoggedIn && member.LoggedInAt is null)
            member.LoggedInAt = DateTime.UtcNow;
        if (request.Stage == OnboardingStage.Completed)
            member.ProfileCompletedAt = DateTime.UtcNow;
        member.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
    }

    public async Task UpdateApiAsync(Guid contractId, string? apiEndpoint, string? apiKey, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        contract.ApiEndpoint = apiEndpoint;
        contract.ApiKey = apiKey;
        contract.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
    }

    public async Task OverrideMemberPathwayAsync(Guid memberId, string pathwayCode, string pathwayTitle, CancellationToken ct = default)
    {
        var member = await contracts.GetMemberByIdAsync(memberId, ct)
            ?? throw new InvalidOperationException("عضو یافت نشد.");
        var code = string.IsNullOrWhiteSpace(pathwayCode) ? HealthPathwayTitles.DefaultCode : pathwayCode.Trim();
        var title = string.IsNullOrWhiteSpace(pathwayTitle) ? null : pathwayTitle.Trim();
        member.AssignedPathwayCode = code;
        member.AssignedPathwayTitle = HealthPathwayTitles.Resolve(code, title);
        member.ManualPathwayOverride = true;
        // عنوان سطل مسیر برای UI — نه ثابت manual_override تا عضو همان لحظه در کارت درست دیده شود
        member.MatchedPathwayTitle = title ?? HealthPathwayTitles.Resolve(code);
        member.UpdatedAt = DateTime.UtcNow;

        // پذیرش‌شده: مسیر پرونده هم با override دستی هم‌تراز شود
        if (member.LinkedPatientId is Guid patientId)
        {
            var patient = await patients.GetByIdAsync(patientId, ct);
            if (patient is not null)
            {
                patient.AssignedPathwayCode = member.AssignedPathwayCode;
                patient.AssignedPathwayTitle = member.AssignedPathwayTitle;
                patient.UpdatedAt = DateTime.UtcNow;
            }
        }

        await uow.SaveChangesAsync(ct);
    }

    public async Task<int> SendBulkSmsAsync(Guid contractId, Guid templateId, string? campaignTitle, IReadOnlyList<Guid>? memberIds, Guid actingUserId, bool asSupervisor, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, includeMembers: true, ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        // ناظر فقط با CanSendReminders و فقط روی قرارداد خودش
        if (asSupervisor)
        {
            if (contract.Supervisor is null || !contract.Supervisor.CanSendReminders || !contract.Supervisor.IsActive)
                throw new UnauthorizedAccessException("ناظر مجاز به ارسال پیامک نیست.");
        }

        var campaign = await smsTemplates.GetByIdAsync(templateId, ct)
            ?? throw new InvalidOperationException("قالب پیامک یافت نشد.");
        if (!campaign.IsActive)
            throw new InvalidOperationException("قالب پیامک غیرفعال است.");
        if (campaign.RequiresEmrUrl)
            throw new InvalidOperationException("این قالب به لینک پرونده الکترونیک نیاز دارد که هنوز فعال نشده است.");

        var targets = contract.Members.AsEnumerable();
        if (memberIds is { Count: > 0 })
            targets = targets.Where(m => memberIds.Contains(m.Id));
        var list = targets.ToList();

        var authCfg = authOptions.Value;
        var kav = kavenegarOptions.Value;
        var clinic = await clinics.GetCurrentAsync(ct);
        var smsProvider = clinic?.SmsProvider ?? ClinicSmsProvider.None;
        if (smsProvider == ClinicSmsProvider.None && kav.IsConfigured)
            smsProvider = ClinicSmsProvider.Kavenegar;

        var providerName = string.IsNullOrWhiteSpace(campaign.ProviderTemplateName)
            ? kav.InviteTemplate
            : campaign.ProviderTemplateName.Trim();
        var tokenKeys = ParseTemplateTokenKeys(campaign.TokenKeysJson);
        var logTitle = string.IsNullOrWhiteSpace(campaignTitle) ? campaign.Title : campaignTitle.Trim();
        var sent = 0;

        foreach (var m in list)
        {
            // تا دادهٔ رستر کامل نباشد دعوت/فعالیت مجاز نیست (اعضای HIS ناقص)
            if (!RosterCompleteness.IsActivityReady(m.Person))
            {
                logger.LogWarning(
                    "SMS رد شد — داده ناقص عضو {MemberId}: {Missing}",
                    m.Id, string.Join(",", RosterCompleteness.MissingFields(m.Person)));
                continue;
            }

            // بای‌پس FixedOtp: بدون درگاه واقعی
            if (!authCfg.HasFixedOtp)
            {
                try
                {
                    if (smsProvider == ClinicSmsProvider.Touba)
                    {
                        var body = FillSmsBodyPreview(campaign.BodyPreview, m, tokenKeys);
                        if (string.IsNullOrWhiteSpace(body))
                            throw new InvalidOperationException("پیش‌نمایش متن قالب برای ارسال طوبی خالی است.");
                        await sms.SendPlainAsync(m.Person.Mobile, body, ct);
                    }
                    else if (smsProvider == ClinicSmsProvider.Kavenegar)
                    {
                        if (string.IsNullOrWhiteSpace(providerName))
                            throw new InvalidOperationException("نام قالب کاوه‌نگار برای این کمپین پیکربندی نشده است.");
                        var tokens = ResolveSmsTokens(m, tokenKeys);
                        await sms.SendTemplateAsync(m.Person.Mobile, providerName, tokens, ct);
                    }
                    else
                    {
                        throw new InvalidOperationException("سامانه پیامک کلینیک پیکربندی نشده است.");
                    }
                    sent++;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "ارسال {Template} به {Phone} ناموفق", campaign.Code, m.Person.Mobile);
                    continue;
                }
            }
            else
            {
                sent++;
            }

            m.SmsInviteCount++;
            m.LastSmsAt = DateTime.UtcNow;
            if (m.OnboardingStage == OnboardingStage.NotSent)
                m.OnboardingStage = OnboardingStage.SmsSent;
            m.UpdatedAt = DateTime.UtcNow;
        }

        var senderLabel = smsProvider == ClinicSmsProvider.Touba
            ? (clinic?.SmsSenderNumber ?? "touba")
            : (FirstNonEmpty(clinic?.SmsSenderNumber, kav.Sender) ?? "kavenegar");

        await contracts.AddSmsLogAsync(new ContractSmsLog
        {
            ContractId = contractId,
            SenderName = senderLabel,
            CampaignTitle = logTitle,
            AudienceLabel = memberIds is { Count: > 0 } ? "selected" : "all",
            MessageTemplate = $"{campaign.Code}:{(authCfg.HasFixedOtp ? "(fixed-otp-bypass)" : smsProvider == ClinicSmsProvider.Touba ? "touba-plain" : providerName)}",
            RecipientCount = sent
        }, ct);
        logger.LogInformation("Bulk SMS قالب {Code} توسط {UserId} برای قرارداد {ContractId}: {Count}", campaign.Code, actingUserId, contractId, sent);
        await uow.SaveChangesAsync(ct);
        return sent;
    }

    private IReadOnlyList<string> ResolveSmsTokens(ContractMember m, IReadOnlyList<string> keys)
    {
        var map = BuildTokenMap(m);
        return keys.Select(k => map.TryGetValue(k, out var v) ? v : string.Empty).ToList();
    }

    private string FillSmsBodyPreview(string? bodyPreview, ContractMember m, IReadOnlyList<string> keys)
    {
        var body = bodyPreview ?? string.Empty;
        var map = BuildTokenMap(m);
        foreach (var key in keys.Concat(SmsTemplateTokenKeys.All).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var val = map.TryGetValue(key, out var v) ? v : string.Empty;
            body = body.Replace("{" + key + "}", val, StringComparison.OrdinalIgnoreCase);
        }
        return body.Trim();
    }

    private Dictionary<string, string> BuildTokenMap(ContractMember m)
    {
        var name = PersonName.Display(m.Person.FirstName, m.Person.LastName);
        var inviteToken = m.InviteToken ?? string.Empty;
        var inviteUrl = BuildInviteUrl(inviteToken);
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [SmsTemplateTokenKeys.Name] = name,
            [SmsTemplateTokenKeys.InviteToken] = inviteToken,
            [SmsTemplateTokenKeys.InviteUrl] = inviteUrl,
            [SmsTemplateTokenKeys.EmrUrl] = string.Empty,
        };
    }

    private static string? FirstNonEmpty(params string?[] values)
    {
        foreach (var v in values)
        {
            if (!string.IsNullOrWhiteSpace(v)) return v.Trim();
        }
        return null;
    }

    private string BuildInviteUrl(string inviteToken)
    {
        // اگر My لیست کاما‌جدا باشد فقط اولین origin پایهٔ لینک دعوت است
        var bas = frontendUrls.Value.PrimaryMy ?? string.Empty;
        if (string.IsNullOrWhiteSpace(bas) || string.IsNullOrWhiteSpace(inviteToken))
            return inviteToken;
        return $"{bas}/?invite={Uri.EscapeDataString(inviteToken)}";
    }

    private static IReadOnlyList<string> ParseTemplateTokenKeys(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [SmsTemplateTokenKeys.InviteToken, SmsTemplateTokenKeys.Name];
        try
        {
            var raw = JsonSerializer.Deserialize<List<string>>(json) ?? [];
            return SmsCampaignTemplateService.NormalizeTokenKeys(raw);
        }
        catch
        {
            return [SmsTemplateTokenKeys.InviteToken, SmsTemplateTokenKeys.Name];
        }
    }

    public async Task<PathwayRulesReapplyResult> SavePathwayRulesAsync(Guid contractId, IReadOnlyList<PathwayRuleInput> rules, bool reapplyMembers = true, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, includeMembers: true, ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        // حذف صریح تا Clear روی navigation باعث یتیم‌شدن ردیف‌ها نشود
        if (contract.PathwayRules.Count > 0)
            contracts.RemovePathwayRules(contract.PathwayRules.ToList());
        contract.PathwayRules.Clear();
        foreach (var r in rules.OrderBy(x => x.Priority))
        {
            contract.PathwayRules.Add(new ContractPathwayRule
            {
                ContractId = contractId,
                LibraryPathwayId = r.LibraryPathwayId,
                Title = r.Title,
                Gender = r.Gender,
                MinAge = r.MinAge,
                MaxAge = r.MaxAge,
                JobCategory = r.JobCategory,
                PathwayCode = r.PathwayCode,
                Priority = r.Priority
            });
        }
        // تغییر فقط‌اولویت: بدون جابه‌جایی خودکار؛ ادمین از «بررسی مجدد» استفاده می‌کند
        var result = reapplyMembers
            ? ReapplyEligibleMembers(contract)
            : new PathwayRulesReapplyResult(0, 0);
        contract.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return result;
    }

    public async Task<PathwayRulesReapplyResult> AttachLibraryPathwaysAsync(Guid contractId, IReadOnlyList<Guid> libraryPathwayIds, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, includeMembers: true, ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        var existingLibIds = contract.PathwayRules
            .Where(r => r.LibraryPathwayId.HasValue)
            .Select(r => r.LibraryPathwayId!.Value)
            .ToHashSet();
        var nextPriority = contract.PathwayRules.Count == 0
            ? 1
            : contract.PathwayRules.Max(r => r.Priority) + 1;

        foreach (var libId in libraryPathwayIds.Distinct())
        {
            if (existingLibIds.Contains(libId)) continue;
            var lib = await pathwayCatalog.GetByIdAsync(libId, includeStations: false, ct)
                ?? throw new InvalidOperationException("مسیر کتابخانه یافت نشد.");
            if (!lib.IsInLibrary || !lib.IsActive)
                throw new InvalidOperationException("این مسیر در کتابخانه فعال نیست.");
            var rule = new ContractPathwayRule
            {
                ContractId = contractId,
                LibraryPathwayId = lib.Id,
                Title = lib.Title,
                Gender = lib.Gender,
                MinAge = lib.MinAge,
                MaxAge = lib.MaxAge,
                JobCategory = lib.JobCategory,
                PathwayCode = lib.Code,
                Priority = nextPriority++
            };
            await contracts.AddPathwayRuleAsync(rule, ct);
            contract.PathwayRules.Add(rule);
        }

        var result = ReapplyEligibleMembers(contract);
        contract.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return result;
    }

    public async Task<PathwayRulesReapplyResult> DetachPathwayRuleAsync(Guid contractId, Guid ruleId, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, includeMembers: true, ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        var rule = contract.PathwayRules.FirstOrDefault(r => r.Id == ruleId)
            ?? await contracts.GetPathwayRuleByIdAsync(ruleId, ct)
            ?? throw new InvalidOperationException("قانون قرارداد یافت نشد.");
        if (rule.ContractId != contractId)
            throw new InvalidOperationException("این قانون متعلق به این قرارداد نیست.");

        contracts.RemovePathwayRules([rule]);
        contract.PathwayRules.Remove(rule);

        // بدون قانون → مسیر پیش‌فرض برای افراد قبل از پذیرش
        var result = ReapplyEligibleMembers(contract);
        contract.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return result;
    }

    public async Task<PathwayRecheckPreviewDto> PreviewPathwayRecheckAsync(Guid contractId, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, includeMembers: true, ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        var rows = new List<PathwayRecheckRowDto>(contract.Members.Count);
        foreach (var m in contract.Members)
        {
            var proposed = ProposePathwayAssignment(contract, m);
            var currentCode = m.AssignedPathwayCode;
            var currentTitle = HealthPathwayTitles.Resolve(m.AssignedPathwayCode, m.AssignedPathwayTitle);
            var admitted = m.LinkedPatientId.HasValue;
            var wouldChange =
                !string.Equals(currentCode, proposed.Code, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(m.MatchedPathwayTitle ?? "", proposed.MatchedTitle ?? "", StringComparison.Ordinal);
            var canApply = !admitted;
            rows.Add(new PathwayRecheckRowDto(
                m.Id,
                PersonName.Display(m.Person.FirstName, m.Person.LastName),
                currentCode,
                currentTitle,
                m.MatchedPathwayTitle,
                proposed.Code,
                proposed.Title,
                proposed.MatchedTitle,
                wouldChange,
                m.ManualPathwayOverride,
                admitted,
                canApply));
        }
        return new PathwayRecheckPreviewDto(rows);
    }

    public async Task<PathwayRecheckApplyResult> ApplyPathwayRecheckAsync(Guid contractId, IReadOnlyList<Guid> memberIds, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, includeMembers: true, ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        var idSet = memberIds.ToHashSet();
        var applied = 0;
        var skipped = 0;
        foreach (var m in contract.Members.Where(x => idSet.Contains(x.Id)))
        {
            if (m.LinkedPatientId.HasValue)
            {
                skipped++;
                continue;
            }
            m.ManualPathwayOverride = false;
            ApplyPathwayRules(contract, m);
            m.UpdatedAt = DateTime.UtcNow;
            applied++;
        }
        contract.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return new PathwayRecheckApplyResult(applied, skipped);
    }

    public async Task<ContractDto?> GetAsync(Guid contractId, CancellationToken ct = default)
    {
        var c = await contracts.GetByIdAsync(contractId, includeMembers: true, ct);
        return c is null ? null : Map(c);
    }

    public async Task<IReadOnlyList<ContractMemberDto>> ListMembersAsync(Guid contractId, CancellationToken ct = default)
    {
        var c = await contracts.GetByIdAsync(contractId, includeMembers: true, ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        return c.Members.Select(MapMember).ToList();
    }

    public async Task<PagedResultDto<ContractMemberDto>> ListMembersPagedAsync(
        Guid contractId, int page, int pageSize, string? q, CancellationToken ct = default)
    {
        _ = await contracts.GetByIdAsync(contractId, includeMembers: false, ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        var p = Paging.ClampPage(page);
        var size = Paging.ClampPageSize(pageSize);
        var (items, total) = await contracts.ListMembersPagedAsync(contractId, (p - 1) * size, size, q, ct);
        return new PagedResultDto<ContractMemberDto>(items.Select(MapMember).ToList(), p, size, total);
    }

    public async Task<IReadOnlyList<ContractDto>> ListByClinicAsync(Guid clinicId, CancellationToken ct = default)
    {
        var list = await contracts.ListByClinicAsync(clinicId, ct);
        var counts = await contracts.CountMembersByContractIdsAsync(list.Select(c => c.Id).ToList(), ct);
        return list.Select(c => Map(c, counts.GetValueOrDefault(c.Id))).ToList();
    }

    public async Task<ContractMemberDto?> GetMemberByInviteTokenAsync(string inviteToken, CancellationToken ct = default)
    {
        var m = await contracts.GetMemberByInviteTokenAsync(inviteToken.Trim().ToUpperInvariant(), ct);
        if (m is null) return null;
        return MapMember(m);
    }

    public async Task<ContractMemberDto?> FindActiveMemberByNationalIdAsync(Guid clinicId, string nationalId, CancellationToken ct = default)
    {
        var nid = IranNationalId.Normalize(nationalId);
        var m = await contracts.FindActiveMemberByNationalIdAsync(clinicId, nid, ct);
        return m is null ? null : MapMember(m);
    }

    private static ContractMemberDto MapMember(ContractMember m)
    {
        var p = m.Person;
        var formStatus = ResolveFormStatus(m);
        return new(
        m.Id, m.ContractId,
        p.FirstName, p.LastName, PersonName.Display(p.FirstName, p.LastName),
        p.NationalId ?? "", p.Mobile,
        p.BirthDate, AgeCalculator.FromBirthDate(p.BirthDate), p.Gender,
        MaritalStatusNormalizer.Normalize(m.MaritalStatus) ?? m.MaritalStatus,
        m.Department, m.JobCategory, m.PersonnelCode,
        m.OnboardingStage.ToString(), m.AssignedPathwayCode,
        HealthPathwayTitles.Resolve(m.AssignedPathwayCode, m.AssignedPathwayTitle),
        m.MatchedPathwayTitle,
        m.ManualPathwayOverride,
        m.LinkedPatientId, m.InviteToken,
        m.SmsInviteCount, m.LastSmsAt,
        m.ProfileProgressPct, m.AbandonedAtStep, m.ProfileCompletedAt,
        formStatus, formStatus == "Submitted",
        p.FatherName, m.ScheduledVisitDate,
        string.IsNullOrWhiteSpace(m.AppointmentStatus)
            ? (m.ScheduledVisitDate is null
                ? ContractAppointmentStatuses.Unscheduled
                : ContractAppointmentStatuses.Pinned)
            : m.AppointmentStatus);
    }

    /// <summary>مذکر/مونث و مترادف‌های اکسل سازمانی → مرد/زن.</summary>
    internal static string NormalizeImportGender(string? raw)
    {
        var g = (raw ?? "").Trim();
        if (g.Contains("زن", StringComparison.Ordinal) || g.Contains("مونث", StringComparison.Ordinal)
            || g.Contains("خانم", StringComparison.Ordinal) || g.Equals("f", StringComparison.OrdinalIgnoreCase)
            || g.Equals("female", StringComparison.OrdinalIgnoreCase) || g == "2")
            return "زن";
        if (g.Contains("مرد", StringComparison.Ordinal) || g.Contains("مذكر", StringComparison.Ordinal)
            || g.Contains("مذکر", StringComparison.Ordinal) || g.Contains("آقا", StringComparison.Ordinal)
            || g.Equals("m", StringComparison.OrdinalIgnoreCase)
            || g.Equals("male", StringComparison.OrdinalIgnoreCase) || g == "1")
            return "مرد";
        return g;
    }

    /// <summary>فقط excel شناخته‌شده؛ بقیه manual تا Source جعلی وارد نشود.</summary>
    internal static string NormalizeMemberSource(string? raw)
    {
        var s = (raw ?? "").Trim();
        return s.Equals("excel", StringComparison.OrdinalIgnoreCase) ? "excel" : "manual";
    }

    /// <summary>میلادی اگر بود؛ وگرنه پارس شمسی؛ هر دو خالی → null (اجباری نیست).</summary>
    internal static DateOnly? ResolveHisBirthDate(DateOnly? gregorian, string? jalaliRaw)
    {
        if (gregorian is not null) return gregorian;
        if (string.IsNullOrWhiteSpace(jalaliRaw)) return null;
        return ShamsiBirthDateParser.TryParse(jalaliRaw, out var parsed, out _) ? parsed : null;
    }

    private async Task RefreshStagingMatchAsync(
        CorporateContract contract, HisPatientStaging staging, CancellationToken ct)
    {
        staging.MatchedPersonId = null;
        staging.MatchedContractMemberId = null;
        staging.DiscrepancyJson = null;

        var nid = IranNationalId.Normalize(staging.NationalId);
        if (!IranNationalId.IsValid(nid))
        {
            staging.MatchStatus = HisPatientMatchStatus.NationalIdInvalid;
            return;
        }

        // ارقام فارسی/عربی روی Person نباید unmatched کاذب بسازند
        var member = contract.Members.FirstOrDefault(m =>
            IranNationalId.Normalize(m.Person.NationalId) == nid);
        if (member is not null)
        {
            staging.MatchStatus = HisPatientMatchStatus.MatchedMember;
            staging.MatchedContractMemberId = member.Id;
            staging.MatchedPersonId = member.PersonId;
            staging.MatchedPerson = member.Person;
            staging.DiscrepancyJson = BuildDiscrepancyJson(staging, member.Person);
            return;
        }

        var person = await persons.GetByNationalIdAsync(nid, ct);
        if (person is not null)
        {
            staging.MatchStatus = HisPatientMatchStatus.MatchedPerson;
            staging.MatchedPersonId = person.Id;
            staging.MatchedPerson = person;
            staging.DiscrepancyJson = BuildDiscrepancyJson(staging, person);
            return;
        }

        staging.MatchStatus = HisPatientMatchStatus.Unmatched;
        staging.MatchedPerson = null;
    }

    private static string? BuildDiscrepancyJson(HisPatientStaging staging, Person person)
    {
        var diffs = new Dictionary<string, object>();
        void Diff(string key, string? his, string? ours)
        {
            var a = PersianTextNormalizer.NormalizePersianLetters((his ?? "").Trim());
            var b = PersianTextNormalizer.NormalizePersianLetters((ours ?? "").Trim());
            if (a.Length == 0 || string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return;
            diffs[key] = new { his = a, nabz = b };
        }

        Diff("firstName", staging.FirstName, person.FirstName);
        Diff("lastName", staging.LastName, person.LastName);
        // تلفن با کانونیکال موبایل — ارقام فارسی false-discrepancy نسازد
        var hisPhone = IranMobile.Normalize(staging.PhoneRaw);
        var oursPhone = IranMobile.Normalize(person.Mobile);
        if (hisPhone.Length > 0 && !string.Equals(hisPhone, oursPhone, StringComparison.Ordinal))
            diffs["phone"] = new { his = hisPhone, nabz = oursPhone };
        Diff("gender", staging.GenderNabz ?? staging.GenderRaw, person.Gender);
        if (staging.BirthDate is DateOnly hisBd && person.BirthDate is DateOnly ourBd && hisBd != ourBd)
            diffs["birthDate"] = new { his = hisBd.ToString("yyyy-MM-dd"), nabz = ourBd.ToString("yyyy-MM-dd") };
        else if (staging.BirthDate is DateOnly onlyHis && person.BirthDate is null)
            diffs["birthDate"] = new { his = onlyHis.ToString("yyyy-MM-dd"), nabz = (string?)null };

        return diffs.Count == 0 ? null : JsonSerializer.Serialize(diffs);
    }

    /// <summary>برای Apply: فیلدهای HIS با Person مچ‌شده ادغام می‌شوند (نبض پر را خالی HIS بازنویسی نمی‌کند).</summary>
    private static (string FirstName, string LastName, string? NationalId, string Mobile, string? Gender)
        MergeStagingWithMatchedPerson(HisPatientStaging staging)
    {
        var person = staging.MatchedPerson;
        var first = staging.FirstName.Trim().Length >= 2
            ? staging.FirstName.Trim()
            : (person?.FirstName ?? "").Trim();
        var last = staging.LastName.Trim().Length >= 2
            ? staging.LastName.Trim()
            : (person?.LastName ?? "").Trim();
        var nid = !string.IsNullOrWhiteSpace(staging.NationalId)
            ? staging.NationalId
            : person?.NationalId;
        var phoneRaw = staging.PhoneRaw;
        var phone = IranMobile.IsValid(IranMobile.Normalize(phoneRaw))
            ? IranMobile.Normalize(phoneRaw)
            : (person is not null && IranMobile.IsValid(IranMobile.Normalize(person.Mobile))
                ? IranMobile.Normalize(person.Mobile)
                : IranMobile.Normalize(phoneRaw));
        var gender = staging.GenderNabz is "مرد" or "زن"
            ? staging.GenderNabz
            : (person?.Gender is "مرد" or "زن" ? person.Gender : staging.GenderNabz);
        return (first, last, nid, phone, gender);
    }

    private static HisPatientStagingDto MapStagingDto(HisPatientStaging s)
    {
        var merged = MergeStagingWithMatchedPerson(s);
        var missing = RosterCompleteness.MissingFields(
            merged.FirstName, merged.LastName, merged.NationalId, merged.Mobile, merged.Gender);
        return new HisPatientStagingDto(
            s.Id, s.ExternalId, s.FirstName, s.LastName, s.NationalId,
            s.PhoneRaw, s.GenderRaw, s.GenderNabz, s.BirthDate,
            s.FatherName, s.MaritalStatus, s.MaritalStatusNabz,
            s.Department, s.DepartmentNabz, s.JobCategory, s.JobCategoryNabz, s.PersonnelCode,
            s.IsActive, s.MatchStatus.ToString(), s.MatchedPersonId, s.MatchedContractMemberId,
            s.DiscrepancyJson, s.LastSyncedAt, s.AppliedAt,
            missing.Count == 0 && s.IsActive, missing);
    }

    /// <summary>اگر مقدار گروه کد مسیر قرارداد/کاتالوگ باشد مسیر را override می‌کند؛ وگرنه false.</summary>
    internal static bool TryApplyPathwayCodeFromGroup(CorporateContract contract, ContractMember member, string? raw)
    {
        var code = (raw ?? "").Trim();
        if (code.Length == 0) return false;

        var known = new HashSet<string>(HealthPathwayTitles.Titles.Keys, StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(contract.DefaultPathwayCode))
            known.Add(contract.DefaultPathwayCode.Trim());
        foreach (var rule in contract.PathwayRules ?? Array.Empty<ContractPathwayRule>())
        {
            if (!string.IsNullOrWhiteSpace(rule.PathwayCode))
                known.Add(rule.PathwayCode.Trim());
        }

        if (!known.Contains(code)) return false;

        var resolved = known.First(k => string.Equals(k, code, StringComparison.OrdinalIgnoreCase));
        member.AssignedPathwayCode = resolved;
        member.AssignedPathwayTitle = HealthPathwayTitles.Resolve(resolved);
        member.MatchedPathwayTitle = member.AssignedPathwayTitle;
        member.ManualPathwayOverride = true;
        return true;
    }

    /// <summary>None / Draft / Submitted از stage و درصد ذخیره‌شده روی عضو.</summary>
    internal static string ResolveFormStatus(ContractMember m)
    {
        if (m.OnboardingStage == OnboardingStage.Completed)
            return "Submitted";
        if (m.ProfileProgressPct > 0 || m.OnboardingStage == OnboardingStage.Abandoned)
            return "Draft";
        return "None";
    }

    public async Task<ContractFunnelStatsDto> GetFunnelStatsAsync(Guid contractId, CancellationToken ct = default)
    {
        var c = await contracts.GetByIdAsync(contractId, includeMembers: true, ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        var members = c.Members;
        var formStatuses = members.Select(ResolveFormStatus).ToList();
        var cutoff = DateTime.UtcNow.AddHours(-48);
        // هشدار تأخیر SMS/مرحله برای ادمین/ناظر (بدون geofence)
        var smsDelayed = members.Count(m =>
            m.OnboardingStage is OnboardingStage.SmsSent or OnboardingStage.LinkOpened
            && m.LastSmsAt is DateTime smsAt && smsAt < cutoff);
        var staleStage = members.Count(m =>
            m.OnboardingStage == OnboardingStage.Abandoned
            || (m.OnboardingStage == OnboardingStage.LinkOpened && m.UpdatedAt < cutoff));
        return new ContractFunnelStatsDto(
            contractId,
            members.Count,
            members.Count(m => m.OnboardingStage == OnboardingStage.NotSent),
            members.Count(m => m.OnboardingStage == OnboardingStage.SmsSent),
            members.Count(m => m.OnboardingStage == OnboardingStage.LinkOpened),
            members.Count(m => m.OnboardingStage == OnboardingStage.LoggedIn),
            members.Count(m => m.OnboardingStage == OnboardingStage.Abandoned),
            members.Count(m => m.OnboardingStage == OnboardingStage.Completed),
            members.Count(m => m.LinkedPatientId.HasValue),
            formStatuses.Count(s => s == "Draft"),
            formStatuses.Count(s => s == "Submitted"),
            smsDelayed,
            staleStage);
    }

    public async Task<MemberSubmittedFormDto?> GetMemberSubmittedFormAsync(
        Guid contractId, Guid memberId, CancellationToken ct = default)
    {
        var member = await contracts.GetMemberByIdAsync(memberId, ct);
        // عضو باید دقیقاً متعلق به همان قرارداد باشد
        if (member is null || member.ContractId != contractId)
            return null;

        if (member.LinkedPatientId is not Guid patientId)
            throw new InvalidOperationException("این عضو هنوز به پرونده بیمار لینک نشده است.");

        var contract = member.Contract
            ?? await contracts.GetByIdAsync(contractId, includeMembers: false, ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");

        // فقط Active — نسخه‌های آرشیو/پیش‌نمایش در PDF عضو نیایند
        var publishedForms = await forms.ListChannelFormsAsync(contract.ClinicId, FormKind.PreAdmit, FormChannel.Active, false, ct);
        if (publishedForms.Count == 0)
            return null;

        // چند فرم Active (مثلاً مرد/زن): اولین پاسخ Submitted را برمی‌گردانیم
        FormDefinition? matchedForm = null;
        FormResponse? response = null;
        foreach (var form in publishedForms)
        {
            var candidate = await forms.GetResponseAsync(patientId, form.Id, ct);
            if (candidate is null || candidate.Status != FormResponseStatus.Submitted)
                continue;
            matchedForm = form;
            response = candidate;
            break;
        }
        if (matchedForm is null || response is null)
            return null;

        var person = member.Person;
        return new MemberSubmittedFormDto(
            member.Id,
            contractId,
            patientId,
            matchedForm.Id,
            matchedForm.Code,
            matchedForm.Title,
            response.SubmittedAt,
            PersonName.Display(person.FirstName, person.LastName),
            person.NationalId ?? "",
            AgeCalculator.FromBirthDate(person.BirthDate),
            person.Gender,
            contract.OrganizationName,
            response.Answers
                .Select(a => new FormAnswerInput(a.ItemCode, a.ValueCode, a.ValueRaw, a.Notes, a.SkippedByRule))
                .ToList());
    }

    /// <summary>
    /// قبل از پذیرش (بدون LinkedPatient) بازمحاسبه؛ پذیرش‌شده‌ها بسته فعلی را نگه می‌دارند تا دستی در نوبت‌دهی عوض شوند.
    /// </summary>
    private static PathwayRulesReapplyResult ReapplyEligibleMembers(CorporateContract contract)
    {
        var recalculated = 0;
        var needsManual = 0;
        foreach (var m in contract.Members)
        {
            if (m.ManualPathwayOverride) continue;
            if (m.LinkedPatientId.HasValue)
            {
                needsManual++;
                continue;
            }
            ApplyPathwayRules(contract, m);
            recalculated++;
        }
        return new PathwayRulesReapplyResult(recalculated, needsManual);
    }

    private async Task SyncLinkedPatientFromMemberAsync(ContractMember member, CancellationToken ct)
    {
        if (member.LinkedPatientId is not Guid patientId) return;
        var patient = await patients.GetByIdAsync(patientId, ct);
        if (patient is null) return;

        var roster = member.Person;
        // یک منبع حقیقت: اگر PersonId یکی است فقط فیلدهای Person را همگام کن
        if (patient.PersonId != member.PersonId)
            throw new InvalidOperationException("هویت عضو و پروندهٔ لینک‌شده ناسازگار است.");
        PersonEnsureHelper.ApplyRosterToPerson(patient.Person, PersonEnsureHelper.FromPerson(roster));

        patient.AssignedPathwayCode = member.AssignedPathwayCode;
        patient.AssignedPathwayTitle = member.AssignedPathwayTitle;
        patient.UpdatedAt = DateTime.UtcNow;

        if (patient.OwnerUserId is Guid ownerId)
        {
            var owner = await users.GetByIdAsync(ownerId, ct);
            if (owner is not null && owner.PersonId == patient.PersonId)
                owner.UpdatedAt = DateTime.UtcNow;
        }
    }

    private readonly record struct ProposedPathway(string Code, string Title, string? MatchedTitle);

    /// <summary>پیشنهاد مسیر بر اساس اولویت (عدد کمتر زودتر)؛ بدون نوشتن روی عضو.</summary>
    private static ProposedPathway ProposePathwayAssignment(CorporateContract contract, ContractMember member)
    {
        var age = AgeCalculator.FromBirthDate(member.Person.BirthDate) ?? 0;
        var memberGender = member.Person.Gender ?? "";
        var rule = contract.PathwayRules
            .OrderBy(r => r.Priority)
            .FirstOrDefault(r =>
                (r.Gender == "همه" || r.Gender == memberGender) &&
                (r.JobCategory == "همه" || r.JobCategory == member.JobCategory) &&
                (!r.MinAge.HasValue || age >= r.MinAge) &&
                (!r.MaxAge.HasValue || age <= r.MaxAge));
        if (rule is null)
        {
            var code = string.IsNullOrWhiteSpace(contract.DefaultPathwayCode)
                ? HealthPathwayTitles.DefaultCode
                : contract.DefaultPathwayCode!;
            var title = HealthPathwayTitles.Resolve(code);
            return new ProposedPathway(code, title, null);
        }
        return new ProposedPathway(
            rule.PathwayCode,
            HealthPathwayTitles.Resolve(rule.PathwayCode, rule.Title),
            rule.Title);
    }

    private static void ApplyPathwayRules(CorporateContract contract, ContractMember member)
    {
        var proposed = ProposePathwayAssignment(contract, member);
        member.AssignedPathwayCode = proposed.Code;
        member.AssignedPathwayTitle = proposed.Title;
        member.MatchedPathwayTitle = proposed.MatchedTitle;
    }

    public async Task<ContractPartnerLogoUploadResult> UploadPartnerLogoAsync(
        Guid contractId, Stream content, string fileName, string contentType, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        await using var ms = new MemoryStream();
        await content.CopyToAsync(ms, ct);
        BrandLogoRules.EnsureValidUpload(contentType, ms.Length);
        ms.Position = 0;

        var contract = await contracts.GetByIdAsync(contractId, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");

        var ext = BrandLogoRules.NormalizeExtension(contentType, fileName);
        var canonical = $"partner-logo{ext}";
        var stored = await files.SaveAsync(
            ms,
            fileName,
            contentType,
            new StorageSaveContext(
                FolderOverride: BrandLogoRules.ContractFolder(contractId),
                CanonicalFileName: canonical),
            ct);

        if (!string.IsNullOrWhiteSpace(contract.PartnerLogoStorageKey)
            && !string.Equals(contract.PartnerLogoStorageKey, stored.StorageKey, StringComparison.Ordinal))
        {
            try { await files.DeleteAsync(contract.PartnerLogoStorageKey, ct); }
            catch { /* بهترین‌تلاش */ }
        }

        contract.PartnerLogoStorageKey = stored.StorageKey;
        contract.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return new ContractPartnerLogoUploadResult(stored.StorageKey, stored.FileName, stored.ContentType, stored.SizeBytes);
    }

    /// <summary>ست/قطع پیوند با ExternalId؛ یک شناسه فقط روی یک قرارداد Active همان کلینیک.</summary>
    private async Task ApplyHisInsuranceLinkAsync(CorporateContract contract, string? hisInsuranceExternalId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(hisInsuranceExternalId))
        {
            contract.HisInsuranceExternalId = null;
            contract.HisInsuranceCode = null;
            contract.HisInsuranceTitle = null;
            return;
        }

        var externalId = hisInsuranceExternalId.Trim();
        var catalog = await hisInsurances.GetByClinicAndExternalIdAsync(contract.ClinicId, externalId, ct)
            ?? throw new InvalidOperationException("این بیمه در کاتالوگ همگام‌شده نیست. اول فهرست بیمه‌ها را همگام کنید.");
        if (!catalog.IsActive)
            throw new InvalidOperationException("این بیمه در حال حاضر در بیمارستان غیرفعال است.");

        var other = await contracts.FindActiveByHisInsuranceExternalIdAsync(
            contract.ClinicId, externalId, excludeContractId: contract.Id, ct);
        if (other is not null)
            throw new InvalidOperationException(
                $"این بیمه الان به قرارداد «{other.Title}» وصل است. اول آنجا را قطع کنید.");

        contract.HisInsuranceExternalId = catalog.ExternalId;
        contract.HisInsuranceCode = catalog.Code;
        contract.HisInsuranceTitle = catalog.Title;
    }

    private static ContractDto Map(CorporateContract c, int? memberCount = null) => new(
        c.Id, c.Code, c.Title, c.OrganizationName, c.Status.ToString(),
        c.Supervisor?.Person.Mobile,
        c.Supervisor is null ? null : PersonName.Display(c.Supervisor.Person.FirstName, c.Supervisor.Person.LastName),
        memberCount ?? c.Members?.Count ?? 0,
        c.DefaultPathwayCode,
        (c.PathwayRules ?? Array.Empty<ContractPathwayRule>())
            .OrderBy(r => r.Priority)
            .Select(r => new ContractPathwayRuleDto(
                r.Id, r.LibraryPathwayId,
                r.Title, r.Gender, r.MinAge, r.MaxAge, r.JobCategory, r.PathwayCode, r.Priority))
            .ToList(),
        c.PartnerLogoStorageKey,
        c.HisInsuranceExternalId,
        c.HisInsuranceCode,
        c.HisInsuranceTitle);
}
