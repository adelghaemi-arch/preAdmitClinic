/*
 File: backend/src/Nabz.Infrastructure/Services/ClinicalFormService.cs
 Description: فرم بالینی — کانال Active/Preview، نسخه‌بندی؛ طراحی Admin؛ visit/صف/hydrate پزشک
 Parent Dependencies: IClinicalFormRepository, IFormChannelPointerRepository, FormAudienceEvaluator
 */

using System.Text.Json;
using System.Text.RegularExpressions;
using Nabz.Application.Abstractions;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Domain.Entities;
using Nabz.Domain.Enums;
using Nabz.Infrastructure.Forms;

namespace Nabz.Infrastructure.Services;

public sealed class ClinicalFormService(
    IClinicalFormRepository clinical,
    IFormRepository preAdmitForms,
    IFormChannelPointerRepository channels,
    IPatientRepository patients,
    IUserRepository users,
    IChartReadModelQueue chartReadModelQueue,
    IUnitOfWork uow) : IClinicalFormService
{
    public const int PackageSchemaVersion = 3;
    public async Task<ClinicalFormSummaryDto> UpsertDefinitionAsync(
        Guid clinicId, Guid actingUserId, bool asClinicAdmin,
        Guid? formId, string code, string title, string? warningText, string targetAudienceJson,
        int? sortOrder, string? specialtyTagsJson = null, CancellationToken ct = default)
    {
        // UC-ADM-27 — طراحی فقط ادمین کلینیک / پلتفرم؛ پزشک دیگر OwnerScope=Specialist نمی‌سازد
        RequireClinicAdminMutate(asClinicAdmin);

        var normalizedCode = code.Trim();
        // هر نسخهٔ پیش‌پذیرش همان کد = رزرو دامنهٔ intake — بالینی نمی‌تواند کد را share کند
        var preAdmitReserved = await preAdmitForms.ListVersionsByCodeAsync(
            clinicId, FormKind.PreAdmit, normalizedCode, includeStructure: false, ct);
        if (preAdmitReserved.Count > 0)
            throw new InvalidOperationException(
                $"کد «{normalizedCode}» برای فرم پیش‌پذیرش رزرو است؛ برای فرم بالینی کد دیگری بگذارید.");

        FormDefinition form;
        if (formId is Guid id)
        {
            form = await clinical.GetDefinitionAsync(id, includeStructure: false, ct)
                ?? throw new InvalidOperationException("فرم بالینی یافت نشد.");
            EnsureCanMutate(form, actingUserId, asClinicAdmin: true);
            EnsureDraftMutable(form);
            form.Title = title;
            form.WarningText = warningText;
            form.TargetAudienceJson = targetAudienceJson ?? "{}";
            if (sortOrder is int so) form.SortOrder = so;
            if (specialtyTagsJson is not null)
                form.SpecialtyTagsJson = NormalizeSpecialtyTagsJson(specialtyTagsJson);
            form.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            var maxVer = await clinical.GetMaxVersionAsync(clinicId, normalizedCode, ct);
            form = new FormDefinition
            {
                ClinicId = clinicId,
                Code = normalizedCode,
                Title = title,
                Version = maxVer + 1,
                WarningText = warningText,
                TargetAudienceJson = targetAudienceJson ?? "{}",
                Status = FormPublishStatus.Draft,
                Kind = FormKind.Clinical,
                OwnerScope = FormOwnerScope.Clinic,
                OwnerUserId = null,
                SortOrder = sortOrder ?? 100,
                SpecialtyTagsJson = NormalizeSpecialtyTagsJson(specialtyTagsJson)
            };
            await clinical.AddDefinitionAsync(form, ct);
            await EnsurePointerAsync(clinicId, normalizedCode, previewId: form.Id, activeId: null, ct);
        }

        await uow.SaveChangesAsync(ct);
        return await MapSummaryAsync(form, ct);
    }

    public async Task UpsertStructureAsync(
        Guid formId, Guid actingUserId, bool asClinicAdmin,
        IReadOnlyList<FormSectionUpsert> sections, IReadOnlyList<FormItemUpsert> items, CancellationToken ct = default)
    {
        RequireClinicAdminMutate(asClinicAdmin);
        var form = await clinical.GetDefinitionAsync(formId, includeStructure: true, ct)
            ?? throw new InvalidOperationException("فرم بالینی یافت نشد.");
        EnsureCanMutate(form, actingUserId, asClinicAdmin: true);
        EnsureDraftMutable(form);

        var sectionByCode = form.Sections.ToDictionary(s => s.Code, StringComparer.OrdinalIgnoreCase);
        foreach (var s in sections.OrderBy(x => x.SortOrder))
        {
            if (s.Id is Guid sid && form.Sections.FirstOrDefault(x => x.Id == sid) is { } existing)
            {
                existing.Code = s.Code;
                existing.Title = s.Title;
                existing.SortOrder = s.SortOrder;
                existing.GuideText = s.GuideText;
                existing.UpdatedAt = DateTime.UtcNow;
                sectionByCode[s.Code] = existing;
            }
            else if (sectionByCode.TryGetValue(s.Code, out var byCode))
            {
                byCode.Title = s.Title;
                byCode.SortOrder = s.SortOrder;
                byCode.GuideText = s.GuideText;
                byCode.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                var created = new FormSection
                {
                    FormId = form.Id,
                    Code = s.Code,
                    Title = s.Title,
                    SortOrder = s.SortOrder,
                    GuideText = s.GuideText
                };
                form.Sections.Add(created);
                sectionByCode[s.Code] = created;
            }
        }

        foreach (var it in items.OrderBy(x => x.SortOrder))
        {
            if (!sectionByCode.TryGetValue(it.SectionCode, out var section))
                throw new InvalidOperationException($"بخش {it.SectionCode} یافت نشد.");

            FormItem? item = it.Id is Guid iid
                ? form.Items.FirstOrDefault(x => x.Id == iid)
                : form.Items.FirstOrDefault(x => x.Code == it.Code);

            if (item is null)
            {
                form.Items.Add(new FormItem
                {
                    FormId = form.Id,
                    SectionId = section.Id,
                    Code = it.Code,
                    LabelFa = it.LabelFa,
                    InputType = it.InputType,
                    Required = it.Required,
                    SortOrder = it.SortOrder,
                    VisibilityRulesJson = it.VisibilityRulesJson ?? "[]",
                    HelpText = it.HelpText,
                    SelectOptionsJson = it.SelectOptionsJson,
                    CodingJson = it.CodingJson ?? "{}"
                });
            }
            else
            {
                item.SectionId = section.Id;
                item.Code = it.Code;
                item.LabelFa = it.LabelFa;
                item.InputType = it.InputType;
                item.Required = it.Required;
                item.SortOrder = it.SortOrder;
                item.VisibilityRulesJson = it.VisibilityRulesJson ?? "[]";
                item.HelpText = it.HelpText;
                item.SelectOptionsJson = it.SelectOptionsJson;
                item.CodingJson = it.CodingJson ?? "{}";
                item.UpdatedAt = DateTime.UtcNow;
            }
        }

        form.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        await EnqueueClinicalSummariesForFormSafeAsync(form.Id, ct);
    }

    public async Task PublishAsync(
        Guid formId, Guid actingUserId, bool asClinicAdmin, bool setActive = true, CancellationToken ct = default)
    {
        RequireClinicAdminMutate(asClinicAdmin);
        var form = await clinical.GetDefinitionAsync(formId, includeStructure: false, ct)
            ?? throw new InvalidOperationException("فرم بالینی یافت نشد.");
        EnsureCanMutate(form, actingUserId, asClinicAdmin: true);
        if (form.Status != FormPublishStatus.Draft)
            throw new InvalidOperationException("فقط نسخهٔ Draft قابل انتشار است.");
        form.Status = FormPublishStatus.Published;
        form.UpdatedAt = DateTime.UtcNow;

        if (setActive)
            await PromoteActiveAsync(form, ct);
        else
            await EnsurePointerAsync(form.ClinicId, form.Code, previewId: form.Id, activeId: null, ct);

        await uow.SaveChangesAsync(ct);
        await EnqueueClinicalSummariesForFormSafeAsync(form.Id, ct);
    }

    public async Task<ClinicalFormSummaryDto> ForkFormAsync(
        Guid formId, Guid actingUserId, bool asClinicAdmin, CancellationToken ct = default)
    {
        RequireClinicAdminMutate(asClinicAdmin);
        var source = await clinical.GetDefinitionAsync(formId, includeStructure: true, ct)
            ?? throw new InvalidOperationException("فرم بالینی یافت نشد.");
        EnsureCanMutate(source, actingUserId, asClinicAdmin: true);
        var next = await clinical.GetMaxVersionAsync(source.ClinicId, source.Code, ct) + 1;
        var fork = CloneDefinition(source, next);
        await clinical.AddDefinitionAsync(fork, ct);
        await EnsurePointerAsync(source.ClinicId, source.Code, previewId: fork.Id, activeId: null, ct);
        await uow.SaveChangesAsync(ct);
        return await MapSummaryAsync(fork, ct);
    }

    public async Task SetChannelAsync(
        Guid clinicId, string code, Guid? activeFormId, Guid? previewFormId, CancellationToken ct = default)
    {
        var normalized = code.Trim();
        if (activeFormId is Guid aid)
        {
            var active = await clinical.GetDefinitionAsync(aid, includeStructure: false, ct)
                ?? throw new InvalidOperationException("فرم Active یافت نشد.");
            if (active.ClinicId != clinicId || !string.Equals(active.Code, normalized, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("فرم Active با کد/کلینیک هم‌خوان نیست.");
            if (active.Status != FormPublishStatus.Published)
                throw new InvalidOperationException("فقط نسخهٔ Published می‌تواند Active شود.");
            await PromoteActiveAsync(active, ct);
        }

        if (previewFormId is Guid pid)
        {
            var preview = await clinical.GetDefinitionAsync(pid, includeStructure: false, ct)
                ?? throw new InvalidOperationException("فرم Preview یافت نشد.");
            if (preview.ClinicId != clinicId || !string.Equals(preview.Code, normalized, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("فرم Preview با کد/کلینیک هم‌خوان نیست.");
            var ptr = await channels.GetAsync(clinicId, FormKind.Clinical, normalized, ct)
                ?? throw new InvalidOperationException("کانال فرم بالینی یافت نشد.");
            ptr.PreviewFormDefinitionId = pid;
            ptr.UpdatedAt = DateTime.UtcNow;
        }

        await uow.SaveChangesAsync(ct);
    }

    public async Task<FormChannelDto?> GetChannelAsync(Guid clinicId, string code, CancellationToken ct = default)
    {
        var ptr = await channels.GetAsync(clinicId, FormKind.Clinical, code.Trim(), ct);
        if (ptr is null) return null;
        int? activeVer = null, previewVer = null;
        if (ptr.ActiveFormDefinitionId is Guid aid)
            activeVer = (await clinical.GetDefinitionAsync(aid, false, ct))?.Version;
        if (ptr.PreviewFormDefinitionId is Guid pid)
            previewVer = (await clinical.GetDefinitionAsync(pid, false, ct))?.Version;
        return new FormChannelDto(ptr.Code, ptr.ActiveFormDefinitionId, activeVer, ptr.PreviewFormDefinitionId, previewVer);
    }

    public async Task<IReadOnlyList<ClinicalFormSummaryDto>> ListVersionsAsync(
        Guid clinicId, string code, CancellationToken ct = default)
    {
        var list = await clinical.ListVersionsByCodeAsync(clinicId, code.Trim(), includeStructure: false, ct);
        var result = new List<ClinicalFormSummaryDto>();
        foreach (var f in list)
            result.Add(await MapSummaryAsync(f, ct));
        return result;
    }

    public async Task ApplyStructureFromPackageFormAsync(
        Guid formId, Guid actingUserId, bool asClinicAdmin, FormPackageFormDto packageForm, CancellationToken ct = default)
    {
        RequireClinicAdminMutate(asClinicAdmin);
        ValidateClinicalPackageForm(packageForm);
        var form = await clinical.GetDefinitionAsync(formId, includeStructure: true, ct)
            ?? throw new InvalidOperationException("فرم بالینی یافت نشد.");
        EnsureCanMutate(form, actingUserId, asClinicAdmin: true);
        EnsureDraftMutable(form);
        form.Title = packageForm.Title.Trim();
        form.SortOrder = packageForm.SortOrder;
        form.WarningText = packageForm.WarningText;
        form.TargetAudienceJson = string.IsNullOrWhiteSpace(packageForm.TargetAudienceJson) ? "{}" : packageForm.TargetAudienceJson;
        form.SpecialtyTagsJson = NormalizeSpecialtyTagsJson(packageForm.SpecialtyTagsJson);
        form.UpdatedAt = DateTime.UtcNow;

        form.Items.Clear();
        form.Sections.Clear();
        AttachPackageStructure(form, packageForm);
        await uow.SaveChangesAsync(ct);
    }

    public async Task<FormPackageDto> ExportPackageAsync(Guid clinicId, CancellationToken ct = default)
    {
        var list = await clinical.ListChannelFormsAsync(clinicId, FormChannel.Active, includeStructure: true, ct);
        var ptrs = await channels.ListByClinicAsync(clinicId, FormKind.Clinical, ct);
        var mapped = new List<FormPackageFormDto>();
        foreach (var form in list)
        {
            var ptr = ptrs.FirstOrDefault(p => string.Equals(p.Code, form.Code, StringComparison.OrdinalIgnoreCase));
            mapped.Add(await MapPackageFormAsync(form, ptr, ct));
        }
        return new FormPackageDto(PackageSchemaVersion, mapped);
    }

    public async Task<IReadOnlyList<ClinicalFormSummaryDto>> ListDefinitionsAsync(
        Guid clinicId, Guid actingUserId, bool asClinicAdmin, CancellationToken ct = default)
    {
        var list = await clinical.ListClinicalCatalogAsync(
            clinicId,
            asClinicAdmin ? null : actingUserId,
            includePeerDrafts: asClinicAdmin,
            ct);
        var summaries = new List<ClinicalFormSummaryDto>();
        foreach (var f in list)
            summaries.Add(await MapSummaryAsync(f, ct));
        return summaries;
    }

    public async Task<ClinicalFormStructureDto?> GetStructureAsync(Guid formId, CancellationToken ct = default)
    {
        var form = await clinical.GetDefinitionAsync(formId, includeStructure: true, ct);
        return form is null ? null : await MapStructureAsync(form, ct);
    }

    public async Task<ClinicalVisitDto> EnsureOpenVisitAsync(
        Guid clinicId, Guid patientId, Guid actingUserId, CancellationToken ct = default)
    {
        var patient = await patients.GetByIdAsync(patientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");
        if (patient.ClinicId != clinicId)
            throw new InvalidOperationException("بیمار متعلق به این کلینیک نیست.");

        var open = await clinical.GetOpenVisitAsync(clinicId, patientId, ct);
        if (open is not null)
            return MapVisit(open);

        var visit = new ClinicalVisit
        {
            ClinicId = clinicId,
            PatientId = patientId,
            OpenedByUserId = actingUserId,
            OpenedAt = DateTime.UtcNow
        };
        await clinical.AddVisitAsync(visit, ct);
        try
        {
            await uow.SaveChangesAsync(ct);
            chartReadModelQueue.EnqueueRebuild(patientId);
            return MapVisit(visit);
        }
        catch (InvalidOperationException ex) when (ex.Message == "CLINICAL_VISIT_OPEN_CONFLICT")
        {
            // مسابقهٔ دو Ensure هم‌زمان (مثلاً React Strict Mode): ایندکس یکتای visit باز
            var raced = await clinical.GetOpenVisitAsync(clinicId, patientId, ct);
            if (raced is not null)
                return MapVisit(raced);
            throw;
        }
    }

    public async Task<ClinicalVisitDto?> GetCurrentVisitAsync(Guid clinicId, Guid patientId, CancellationToken ct = default)
    {
        var open = await clinical.GetOpenVisitAsync(clinicId, patientId, ct);
        return open is null ? null : MapVisit(open);
    }

    public async Task<ClinicalVisitDto> AttachHisReceptionAsync(
        Guid visitId, string? externalHisReceptionId, string? hisInsuranceExternalId, CancellationToken ct = default)
    {
        var visit = await clinical.GetVisitAsync(visitId, ct)
            ?? throw new InvalidOperationException("جلسه یافت نشد.");
        if (visit.ClosedAt is not null)
            throw new InvalidOperationException("جلسه بسته است؛ اتصال مراجعه ممکن نیست.");

        // خالی = قطع لینک
        var rid = string.IsNullOrWhiteSpace(externalHisReceptionId) ? null : externalHisReceptionId.Trim();
        var ins = string.IsNullOrWhiteSpace(hisInsuranceExternalId) ? null : hisInsuranceExternalId.Trim();
        visit.ExternalHisReceptionId = rid;
        visit.HisInsuranceExternalId = rid is null ? null : ins;
        visit.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return MapVisit(visit);
    }

    public async Task<ClinicalVisitDto> CloseVisitAsync(Guid visitId, Guid actingUserId, CancellationToken ct = default)
    {
        var visit = await clinical.GetVisitAsync(visitId, ct)
            ?? throw new InvalidOperationException("جلسه ویزیت یافت نشد.");
        // هر پزشک کلینیک می‌تواند ببندد؛ ویزیت جدید فقط با EnsureOpen دستی
        if (visit.ClosedAt is not null)
            return MapVisit(visit);

        visit.ClosedAt = DateTime.UtcNow;
        visit.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return MapVisit(visit);
    }

    public async Task<IReadOnlyList<ClinicalQueueItemDto>> GetFormQueueAsync(
        Guid clinicId, Guid patientId, Guid actingUserId, Guid visitId, CancellationToken ct = default)
    {
        var patient = await patients.GetByIdAsync(patientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");
        var visit = await clinical.GetVisitAsync(visitId, ct)
            ?? throw new InvalidOperationException("جلسه ویزیت یافت نشد.");
        if (visit.PatientId != patientId || visit.ClinicId != clinicId)
            throw new InvalidOperationException("جلسه ویزیت با بیمار/کلینیک هم‌خوان نیست.");

        // صف ویزیت پزشک: فقط نسخهٔ Active هر کد — نه کاتالوگ draft/نسخه‌های آرشیو
        var channelForms = await clinical.ListChannelFormsAsync(clinicId, FormChannel.Active, includeStructure: false, ct);
        var published = channelForms
            .Where(f => f.Status == FormPublishStatus.Published)
            .GroupBy(f => f.Code, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(x => x.Version).First())
            .ToList();
        var mine = await clinical.ListVisitResponsesByAuthorAsync(visitId, actingUserId, ct);
        var mineByForm = mine.ToDictionary(r => r.FormId);
        var doctor = await users.GetByIdAsync(actingUserId, ct);
        var specialtyCode = doctor?.SpecialtyCode;

        var ranked = published
            .Select(f =>
            {
                var match = FormAudienceEvaluator.MatchesFormAudience(f, patient, out var reason);
                var score = ComputeAudiencePriority(f, patient, match);
                var specialtyMatch = MatchesSpecialty(specialtyCode, f.SpecialtyTagsJson);
                mineByForm.TryGetValue(f.Id, out var resp);
                return new
                {
                    Form = f,
                    Match = match,
                    Reason = reason,
                    Score = score,
                    SpecialtyMatch = specialtyMatch,
                    Resp = resp
                };
            })
            // AudienceMatch → AudienceScore → SpecialtyMatch → SortOrder → Title
            .OrderByDescending(x => x.Match)
            .ThenByDescending(x => x.Score)
            .ThenByDescending(x => x.SpecialtyMatch)
            .ThenBy(x => x.Form.SortOrder)
            .ThenBy(x => x.Form.Title)
            .Select((x, idx) => new ClinicalQueueItemDto(
                x.Form.Id, x.Form.Code, x.Form.Title,
                x.Form.OwnerScope.ToString(), x.Form.OwnerUserId,
                idx + 1, x.Match, x.Match ? null : x.Reason,
                x.Resp?.Status.ToString(), x.Resp?.Id,
                x.SpecialtyMatch))
            .ToList();

        return ranked;
    }

    public async Task<ClinicalResponseDto> SaveResponseAsync(
        Guid patientId, Guid formId, Guid visitId, Guid actingUserId,
        FormResponseStatus status, IReadOnlyList<FormAnswerInput> answers,
        bool? includeAudienceHidden = null, CancellationToken ct = default)
    {
        answers ??= Array.Empty<FormAnswerInput>();
        var patient = await patients.GetByIdAsync(patientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");
        var visit = await clinical.GetVisitAsync(visitId, ct)
            ?? throw new InvalidOperationException("جلسه ویزیت یافت نشد.");
        if (visit.ClosedAt is not null)
            throw new InvalidOperationException("جلسه ویزیت بسته شده است.");
        if (visit.PatientId != patientId)
            throw new InvalidOperationException("جلسه متعلق به این بیمار نیست.");

        var form = await clinical.GetDefinitionAsync(formId, includeStructure: true, ct)
            ?? throw new InvalidOperationException("فرم بالینی یافت نشد.");
        if (form.Status != FormPublishStatus.Published && status == FormResponseStatus.Submitted)
            throw new InvalidOperationException("فرم منتشر نشده است.");
        // submit فقط روی نسخهٔ Active کانال — جلوگیری از ارسال روی Preview/آرشیو
        if (status == FormResponseStatus.Submitted)
        {
            var active = await clinical.ResolveByChannelAsync(
                form.ClinicId, form.Code, FormChannel.Active, includeStructure: false, ct);
            if (active is null || active.Id != form.Id)
                throw new InvalidOperationException("فقط نسخهٔ فعال فرم قابل ارسال است.");
        }

        var response = await clinical.GetClinicalResponseAsync(patientId, formId, actingUserId, visitId, ct);
        if (response is null)
        {
            response = new FormResponse
            {
                PatientId = patientId,
                FormId = formId,
                FormCode = form.Code,
                FormVersion = form.Version,
                Status = FormResponseStatus.Draft,
                AuthorUserId = actingUserId,
                VisitId = visitId,
                IncludeAudienceHidden = includeAudienceHidden ?? false
            };
            await clinical.AddResponseAsync(response, ct);
        }
        else
        {
            response.FormVersion = form.Version;
            if (includeAudienceHidden is bool flag)
                response.IncludeAudienceHidden = flag;
        }

        // merge پاسخ‌ها؛ فیلدهای خالی اجباری نیستند مگر submit و Required+visible
        var existingByCode = response.Answers.ToDictionary(a => a.ItemCode, StringComparer.OrdinalIgnoreCase);
        foreach (var input in answers)
        {
            if (existingByCode.TryGetValue(input.ItemCode, out var row))
            {
                row.ValueCode = input.ValueCode;
                row.ValueRaw = input.ValueRaw;
                row.Notes = input.Notes;
                row.SkippedByRule = input.SkippedByRule;
                row.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                var created = new FormAnswer
                {
                    ResponseId = response.Id,
                    ItemCode = input.ItemCode,
                    ValueCode = input.ValueCode,
                    ValueRaw = input.ValueRaw,
                    Notes = input.Notes,
                    SkippedByRule = input.SkippedByRule
                };
                // Fake/EF هر دو Answers را از AddAnswer همگام می‌کنند — دوبار Add نکن
                await clinical.AddAnswerAsync(created, ct);
                if (!response.Answers.Contains(created))
                    response.Answers.Add(created);
                existingByCode[input.ItemCode] = created;
            }
        }

        if (status == FormResponseStatus.Submitted)
        {
            var answerMap = response.Answers.ToDictionary(
                a => a.ItemCode,
                a => a.ValueCode ?? a.ValueRaw,
                StringComparer.OrdinalIgnoreCase);
            foreach (var item in form.Items)
            {
                if (!item.Required) continue;
                // با override، آیتم مخفی مخاطب هم اگر required باشد باید پر شود وقتی در payload آمده؛
                // ولی اجباری‌کردن همهٔ مخفی‌ها بدون پر کردن پزشک ممنوع — فقط visible یا include
                var audienceVisible = FormAudienceEvaluator.IsItemVisible(item, patient, answerMap);
                if (!audienceVisible && !response.IncludeAudienceHidden) continue;
                if (!answerMap.TryGetValue(item.Code, out var v) || string.IsNullOrWhiteSpace(v))
                {
                    // وقتی override روشن است، required فقط اگر پزشک آن را واقعاً دیده/فرستاده — از payload موجود
                    if (!audienceVisible && !existingByCode.ContainsKey(item.Code)) continue;
                    throw new InvalidOperationException($"فیلد الزامی «{item.LabelFa}» تکمیل نشده است.");
                }
            }

            response.Status = FormResponseStatus.Submitted;
            response.SubmittedAt = DateTime.UtcNow;
        }
        else
        {
            response.Status = FormResponseStatus.Draft;
            response.SubmittedAt = null;
        }

        response.UpdatedAt = DateTime.UtcNow;

        // فقط concept store — ستون‌های Patient/Person از مسیر Owner باقی می‌مانند
        await UpsertConceptsFromAnswersAsync(patientId, form, response, actingUserId, ct);

        await uow.SaveChangesAsync(ct);
        try
        {
            chartReadModelQueue.EnqueueClinicalSummaryRebuild(response.Id);
        }
        catch
        {
            // صف نباید ذخیرهٔ پاسخ را بشکند
        }

        return MapResponse(response);
    }

    public async Task<ClinicalResponseDto?> GetMyResponseAsync(
        Guid patientId, Guid formId, Guid visitId, Guid actingUserId, CancellationToken ct = default)
    {
        var response = await clinical.GetClinicalResponseAsync(patientId, formId, actingUserId, visitId, ct);
        return response is null ? null : MapResponse(response);
    }

    public async Task<IReadOnlyList<ClinicalPeerResponseDto>> ListPeerResponsesAsync(
        Guid patientId, Guid actingUserId, Guid? visitId, CancellationToken ct = default)
    {
        var peers = await clinical.ListPeerResponsesAsync(patientId, actingUserId, visitId, ct);
        var result = new List<ClinicalPeerResponseDto>();
        foreach (var r in peers)
        {
            var form = r.Form ?? await clinical.GetDefinitionAsync(r.FormId, includeStructure: true, ct);
            if (form is null) continue;

            var filled = r.Answers
                .Where(a => !a.SkippedByRule
                            && (!string.IsNullOrWhiteSpace(a.ValueCode) || !string.IsNullOrWhiteSpace(a.ValueRaw)))
                .ToList();
            if (filled.Count == 0) continue;

            var sections = form.Sections.OrderBy(s => s.SortOrder).Select(sec =>
            {
                var codes = form.Items.Where(i => i.SectionId == sec.Id).Select(i => i.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var rows = filled
                    .Where(a => codes.Contains(a.ItemCode))
                    .Select(a => new FormAnswerInput(a.ItemCode, a.ValueCode, a.ValueRaw, a.Notes, a.SkippedByRule))
                    .ToList();
                return new ClinicalPeerSectionDto(sec.Code, sec.Title, rows);
            }).Where(s => s.FilledAnswers.Count > 0).ToList();

            result.Add(new ClinicalPeerResponseDto(
                r.Id, r.FormId, r.FormCode, form.Title, r.AuthorUserId!.Value,
                r.Status.ToString(), r.SubmittedAt, sections));
        }

        return result;
    }

    public async Task<ClinicalHydrateDto> HydrateAsync(
        Guid formId, Guid patientId, Guid visitId, Guid actingUserId, CancellationToken ct = default)
    {
        var form = await clinical.GetDefinitionAsync(formId, includeStructure: true, ct)
            ?? throw new InvalidOperationException("فرم بالینی یافت نشد.");
        var patient = await patients.GetByIdAsync(patientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");
        var visit = await clinical.GetVisitAsync(visitId, ct)
            ?? throw new InvalidOperationException("جلسه ویزیت یافت نشد.");

        var audienceOk = FormAudienceEvaluator.MatchesFormAudience(form, patient, out var reason);
        var my = await clinical.GetClinicalResponseAsync(patientId, formId, actingUserId, visitId, ct);
        var concepts = await clinical.ListConceptsAsync(patientId, ct);
        var conceptLookup = concepts.ToDictionary(
            c => $"{c.System}|{c.ConceptKey}",
            c => c,
            StringComparer.OrdinalIgnoreCase);

        var answerMap = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (my is not null)
        {
            foreach (var a in my.Answers)
                answerMap[a.ItemCode] = a.ValueCode ?? a.ValueRaw;
        }

        var prefill = new List<FormAnswerInput>();
        foreach (var item in form.Items)
        {
            // ردیف پاسخ خود پزشک (حتی خالی عمدی) مانع prefill مفهومی است
            if (my is not null && answerMap.ContainsKey(item.Code))
            {
                var mineAns = my.Answers.First(a => a.ItemCode.Equals(item.Code, StringComparison.OrdinalIgnoreCase));
                prefill.Add(new FormAnswerInput(mineAns.ItemCode, mineAns.ValueCode, mineAns.ValueRaw, mineAns.Notes, mineAns.SkippedByRule));
                continue;
            }

            var cref = FormConceptCoding.Resolve(item.Code, item.CodingJson);
            if (conceptLookup.TryGetValue($"{cref.System}|{cref.ConceptKey}", out var cv)
                && (!string.IsNullOrWhiteSpace(cv.ValueCode) || !string.IsNullOrWhiteSpace(cv.ValueRaw)))
            {
                var conceptVal = cv.ValueCode ?? cv.ValueRaw;
                // شماره پرسنلی ≠ شناسه پرونده؛ GUID از concept مشترک قدیمی را روی پرسنلی نریز
                if (!(IsPersonnelNumberItem(item) && LooksLikeGuid(conceptVal)))
                {
                    prefill.Add(new FormAnswerInput(item.Code, cv.ValueCode, cv.ValueRaw, cv.Notes, false));
                    answerMap[item.Code] = conceptVal;
                    continue;
                }
            }

            // demographics بیمار فقط برای prefillFromPatient شناخته‌شده
            var demo = TryPrefillFromPatient(item, patient);
            if (demo is not null)
            {
                prefill.Add(demo);
                answerMap[item.Code] = demo.ValueCode ?? demo.ValueRaw;
            }
        }

        var includeHidden = my?.IncludeAudienceHidden == true;
        var visible = includeHidden
            ? form.Items.Select(i => i.Code).ToList()
            : form.Items
                .Where(i => FormAudienceEvaluator.IsItemVisible(i, patient, answerMap))
                .Select(i => i.Code)
                .ToList();

        return new ClinicalHydrateDto(
            await MapStructureAsync(form, ct),
            MapVisit(visit),
            my is null ? null : MapResponse(my),
            visible,
            prefill,
            audienceOk ? null : reason,
            includeHidden);
    }

    private async Task UpsertConceptsFromAnswersAsync(
        Guid patientId, FormDefinition form, FormResponse response, Guid actingUserId, CancellationToken ct)
    {
        var itemsByCode = form.Items.ToDictionary(i => i.Code, StringComparer.OrdinalIgnoreCase);
        foreach (var answer in response.Answers)
        {
            if (answer.SkippedByRule) continue;
            if (!itemsByCode.TryGetValue(answer.ItemCode, out var item)) continue;

            var cref = FormConceptCoding.Resolve(item.Code, item.CodingJson);
            var existing = await clinical.GetConceptAsync(patientId, cref.System, cref.ConceptKey, ct);
            var cleared = string.IsNullOrWhiteSpace(answer.ValueCode) && string.IsNullOrWhiteSpace(answer.ValueRaw);
            // GUID روی شماره پرسنلی مفهوم معتبر نیست — مثل خالی ذخیره کن تا concept آلوده نشود
            if (!cleared && IsPersonnelNumberItem(item)
                && (LooksLikeGuid(answer.ValueCode) || LooksLikeGuid(answer.ValueRaw)))
                cleared = true;

            // پاک‌سازی عمدی: concept متناظر هم خالی شود تا hydrate دوباره پر نکند
            if (cleared)
            {
                if (existing is null) continue;
                existing.ValueCode = null;
                existing.ValueRaw = null;
                existing.Notes = null;
                existing.SourceResponseId = response.Id;
                existing.UpdatedByUserId = actingUserId;
                existing.UpdatedAt = DateTime.UtcNow;
                continue;
            }

            if (existing is null)
            {
                await clinical.AddConceptAsync(new PatientConceptValue
                {
                    PatientId = patientId,
                    System = cref.System,
                    ConceptKey = cref.ConceptKey,
                    ValueCode = answer.ValueCode,
                    ValueRaw = answer.ValueRaw,
                    Notes = answer.Notes,
                    SourceResponseId = response.Id,
                    UpdatedByUserId = actingUserId
                }, ct);
            }
            else
            {
                existing.ValueCode = answer.ValueCode;
                existing.ValueRaw = answer.ValueRaw;
                existing.Notes = answer.Notes;
                existing.SourceResponseId = response.Id;
                existing.UpdatedByUserId = actingUserId;
                existing.UpdatedAt = DateTime.UtcNow;
            }
        }
    }

    /// <summary>کد/شماره پرسنلی سازمانی — ورودی دستی؛ با Patient.Id یکی نیست.</summary>
    internal static bool IsPersonnelNumberItem(FormItem item)
    {
        var code = item.Code ?? "";
        if (Regex.IsMatch(code, @"personnel|perscode|employee.?code|emp.?no|emp.?code",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return true;
        var label = Regex.Replace(item.LabelFa ?? "", @"\s+", " ").Trim();
        if (Regex.IsMatch(label, @"شماره\s*پرسنلی|کد\s*پرسنلی|کدپرسنلی"))
            return true;
        if (string.IsNullOrWhiteSpace(item.CodingJson)) return false;
        try
        {
            using var doc = JsonDocument.Parse(item.CodingJson);
            if (doc.RootElement.TryGetProperty("aiTags", out var tags)
                && tags.ValueKind == JsonValueKind.Array)
            {
                foreach (var t in tags.EnumerateArray())
                {
                    var s = t.GetString() ?? "";
                    if (Regex.IsMatch(s, @"personnelcode|personnel|employeecode",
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

    internal static bool LooksLikeGuid(string? value) =>
        Guid.TryParse((value ?? "").Trim(), out _);

    private static FormAnswerInput? TryPrefillFromPatient(FormItem item, Patient patient)
    {
        if (string.IsNullOrWhiteSpace(item.PrefillFromPatient)) return null;
        var person = patient.Person;
        return item.PrefillFromPatient.Trim().ToLowerInvariant() switch
        {
            // هویت از پرونده — پزشک دوباره تایپ نکند (ویزیت ECG/اکو/…)
            "fullname" or "full_name" when !string.IsNullOrWhiteSpace(ComposeFullName(person))
                => new FormAnswerInput(item.Code, null, ComposeFullName(person), null, false),
            "firstname" or "first_name" when !string.IsNullOrWhiteSpace(person.FirstName)
                => new FormAnswerInput(item.Code, null, person.FirstName, null, false),
            "lastname" or "last_name" when !string.IsNullOrWhiteSpace(person.LastName)
                => new FormAnswerInput(item.Code, null, person.LastName, null, false),
            "nationalid" or "national_id" when !string.IsNullOrWhiteSpace(person.NationalId)
                => new FormAnswerInput(item.Code, null, person.NationalId, null, false),
            "phone" or "mobile" when !string.IsNullOrWhiteSpace(person.Mobile)
                => new FormAnswerInput(item.Code, null, person.Mobile, null, false),
            "patientid" or "id" => new FormAnswerInput(item.Code, null, patient.Id.ToString(), null, false),
            "birthdate" or "birth_date" when person.BirthDate is DateOnly bd
                => new FormAnswerInput(item.Code, null, bd.ToString("yyyy-MM-dd"), null, false),
            "gender" when !string.IsNullOrWhiteSpace(person.Gender)
                => new FormAnswerInput(item.Code, person.Gender, person.Gender, null, false),
            "maritalstatus" or "marital_status" when !string.IsNullOrWhiteSpace(patient.MaritalStatus)
                => new FormAnswerInput(item.Code, patient.MaritalStatus, patient.MaritalStatus, null, false),
            "age" when person.BirthDate is DateOnly birth
                => new FormAnswerInput(item.Code, null, AgeYears(birth).ToString(), null, false),
            _ => null
        };
    }

    private static string ComposeFullName(Person person) =>
        $"{person.FirstName} {person.LastName}".Trim();

    private static int AgeYears(DateOnly birth)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - birth.Year;
        if (birth > today.AddYears(-age)) age--;
        return Math.Max(0, age);
    }

    public async Task<FormPackageImportResult> ImportPackageAsync(
        Guid clinicId, FormPackageDto package, CancellationToken ct = default)
    {
        if (package.SchemaVersion != PackageSchemaVersion && package.SchemaVersion != 2)
            throw new InvalidOperationException($"schemaVersion پشتیبانی‌نشده: {package.SchemaVersion}");
        if (package.Forms is null || package.Forms.Count == 0)
            throw new InvalidOperationException("بسته خالی است.");

        var codes = new List<string>();
        foreach (var pf in package.Forms)
        {
            ValidateClinicalPackageForm(pf);
            var code = pf.Code.Trim();
            var preAdmitReserved = await preAdmitForms.ListVersionsByCodeAsync(
                clinicId, FormKind.PreAdmit, code, includeStructure: false, ct);
            if (preAdmitReserved.Count > 0)
                throw new InvalidOperationException(
                    $"کد «{code}» برای فرم پیش‌پذیرش رزرو است؛ برای فرم بالینی کد دیگری بگذارید.");

            var maxVer = await clinical.GetMaxVersionAsync(clinicId, code, ct);
            var version = pf.Version > maxVer ? pf.Version : maxVer + 1;
            var status = string.Equals(pf.Status, "published", StringComparison.OrdinalIgnoreCase)
                ? FormPublishStatus.Published
                : FormPublishStatus.Draft;

            // insert-only — seed هر بار نسخهٔ جدید می‌سازد؛ mutate روی Published ممنوع
            var form = new FormDefinition
            {
                ClinicId = clinicId,
                Code = code,
                Title = pf.Title.Trim(),
                Version = version,
                SortOrder = pf.SortOrder,
                WarningText = pf.WarningText,
                TargetAudienceJson = string.IsNullOrWhiteSpace(pf.TargetAudienceJson) ? "{}" : pf.TargetAudienceJson,
                Status = status,
                Kind = FormKind.Clinical,
                OwnerScope = FormOwnerScope.Clinic,
                OwnerUserId = null,
                SpecialtyTagsJson = NormalizeSpecialtyTagsJson(pf.SpecialtyTagsJson)
            };
            AttachPackageStructure(form, pf);
            await clinical.AddDefinitionAsync(form, ct);
            await uow.SaveChangesAsync(ct);

            Guid? activeId = status == FormPublishStatus.Published ? form.Id : null;
            Guid? previewId = form.Id;
            if (pf.Channel?.ActiveVersion is int av)
            {
                var match = (await clinical.ListVersionsByCodeAsync(clinicId, code, false, ct))
                    .FirstOrDefault(x => x.Version == av && x.Status == FormPublishStatus.Published);
                if (match is not null) activeId = match.Id;
            }
            if (pf.Channel?.PreviewVersion is int pv)
            {
                var match = (await clinical.ListVersionsByCodeAsync(clinicId, code, false, ct))
                    .FirstOrDefault(x => x.Version == pv);
                if (match is not null) previewId = match.Id;
            }

            if (activeId is Guid aid)
            {
                var activeForm = await clinical.GetDefinitionAsync(aid, false, ct)
                    ?? throw new InvalidOperationException("Active پس از import یافت نشد.");
                await PromoteActiveAsync(activeForm, ct);
            }
            await EnsurePointerAsync(clinicId, code, previewId, activeId: null, ct);
            if (activeId is Guid a2)
            {
                var ptr = await channels.GetAsync(clinicId, FormKind.Clinical, code, ct);
                if (ptr is not null)
                {
                    ptr.ActiveFormDefinitionId = a2;
                    ptr.UpdatedAt = DateTime.UtcNow;
                }
            }
            await uow.SaveChangesAsync(ct);
            codes.Add(form.Code);
        }

        return new FormPackageImportResult(codes.Count, codes);
    }

    private static void AttachPackageStructure(FormDefinition form, FormPackageFormDto pf)
    {
        var sectionByCode = new Dictionary<string, FormSection>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in pf.Sections.OrderBy(x => x.SortOrder))
        {
            var sec = new FormSection
            {
                FormId = form.Id,
                Code = s.Code,
                Title = s.Title,
                SortOrder = s.SortOrder,
                GuideText = s.GuideText,
                TimeWindowHint = s.TimeWindowHint
            };
            form.Sections.Add(sec);
            sectionByCode[s.Code] = sec;
        }

        foreach (var i in pf.Items.OrderBy(x => x.SortOrder))
        {
            if (!sectionByCode.TryGetValue(i.SectionCode, out var section))
                throw new InvalidOperationException($"بخش {i.SectionCode} یافت نشد.");
            form.Items.Add(new FormItem
            {
                FormId = form.Id,
                SectionId = section.Id,
                Code = i.Code,
                LabelFa = i.LabelFa,
                InputType = i.InputType,
                Required = i.Required,
                SortOrder = i.SortOrder,
                VisibilityRulesJson = i.VisibilityRulesJson ?? "[]",
                HelpText = i.HelpText,
                SelectOptionsJson = i.SelectOptionsJson,
                CodingJson = i.CodingJson ?? "{}",
                NotesPolicy = string.IsNullOrWhiteSpace(i.NotesPolicy) ? "never" : i.NotesPolicy,
                PrefillFromPatient = i.PrefillFromPatient,
                ReadOnlyIfPrefill = i.ReadOnlyIfPrefill
            });
        }
    }

    private static void ValidateClinicalPackageForm(FormPackageFormDto pf)
    {
        if (string.IsNullOrWhiteSpace(pf.Code) || string.IsNullOrWhiteSpace(pf.Title))
            throw new InvalidOperationException("کد و عنوان فرم الزامی است.");
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(
                string.IsNullOrWhiteSpace(pf.TargetAudienceJson) ? "{}" : pf.TargetAudienceJson);
            if (doc.RootElement.TryGetProperty("gender", out var g))
            {
                var gender = g.GetString();
                if (!string.IsNullOrWhiteSpace(gender) && gender is not ("مرد" or "زن" or "همه"))
                    throw new InvalidOperationException($"جنسیت مخاطب نامعتبر: {gender}");
            }
        }
        catch (System.Text.Json.JsonException)
        {
            throw new InvalidOperationException($"TargetAudienceJson نامعتبر برای فرم {pf.Code}");
        }

        foreach (var item in pf.Items)
        {
            try
            {
                using var rules = System.Text.Json.JsonDocument.Parse(
                    string.IsNullOrWhiteSpace(item.VisibilityRulesJson) ? "[]" : item.VisibilityRulesJson);
                if (rules.RootElement.ValueKind != System.Text.Json.JsonValueKind.Array)
                    throw new InvalidOperationException($"visibilityRules باید آرایه باشد: {item.Code}");
                foreach (var rule in rules.RootElement.EnumerateArray())
                {
                    if (!rule.TryGetProperty("field", out var fieldEl)) continue;
                    var field = fieldEl.GetString();
                    if (field is not ("maritalStatus" or "age" or "gender"))
                        throw new InvalidOperationException($"field ناشناخته در {item.Code}: {field}");
                }
            }
            catch (System.Text.Json.JsonException)
            {
                throw new InvalidOperationException($"VisibilityRulesJson نامعتبر: {item.Code}");
            }
        }
    }

    private static int ComputeAudiencePriority(FormDefinition form, Patient patient, bool match)
    {
        if (!match) return 0;
        var score = 10;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(
                string.IsNullOrWhiteSpace(form.TargetAudienceJson) ? "{}" : form.TargetAudienceJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("gender", out var g) && g.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                var gs = g.GetString() ?? "";
                if (!string.IsNullOrWhiteSpace(gs) && gs is not ("همه" or "all" or "*"))
                    score += 5;
            }
            if (root.TryGetProperty("ageMin", out _) || root.TryGetProperty("ageMax", out _))
                score += 3;
        }
        catch
        {
            // JSON نامعتبر — فقط SortOrder
        }

        return score;
    }

    private static void RequireClinicAdminMutate(bool asClinicAdmin)
    {
        if (!asClinicAdmin)
            throw new UnauthorizedAccessException("طراحی/انتشار فرم بالینی فقط برای ادمین کلینیک یا ادمین کل مجاز است.");
    }

    private static void EnsureCanMutate(FormDefinition form, Guid actingUserId, bool asClinicAdmin)
    {
        if (form.Kind != FormKind.Clinical)
            throw new InvalidOperationException("فقط فرم بالینی از این سرویس قابل ویرایش است.");

        // mutate جدید فقط سطح کلینیک؛ فرم‌های قدیمی Specialist فقط خواندنی در صف تکمیل می‌مانند
        if (form.OwnerScope != FormOwnerScope.Clinic || !asClinicAdmin)
            throw new UnauthorizedAccessException("فقط ادمین کلینیک / ادمین کل می‌تواند فرم بالینی کلینیک را ویرایش کند.");
        _ = actingUserId;
    }

    private async Task<ClinicalFormSummaryDto> MapSummaryAsync(FormDefinition f, CancellationToken ct)
    {
        var (isActive, isPreview) = await ChannelFlagsAsync(f, ct);
        return new ClinicalFormSummaryDto(
            f.Id, f.Code, f.Title, f.Status.ToString(), f.Version,
            f.OwnerScope.ToString(), f.OwnerUserId, f.SortOrder, f.TargetAudienceJson, f.SpecialtyTagsJson,
            isActive, isPreview);
    }

    private async Task<ClinicalFormStructureDto> MapStructureAsync(FormDefinition form, CancellationToken ct)
    {
        var (isActive, isPreview) = await ChannelFlagsAsync(form, ct);
        return new ClinicalFormStructureDto(
            form.Id, form.Code, form.Title, form.Status.ToString(), form.Version,
            form.OwnerScope.ToString(), form.OwnerUserId, form.TargetAudienceJson, form.WarningText,
            form.Sections.OrderBy(s => s.SortOrder).Select(s => new FormSectionDto(s.Id, s.Code, s.Title, s.SortOrder, s.GuideText)).ToList(),
            form.Items.OrderBy(i => i.SortOrder).Select(i => new FormItemDto(
                i.Id, i.SectionId, i.Code, i.LabelFa, i.InputType, i.Required, i.SortOrder,
                i.VisibilityRulesJson, i.HelpText, i.NotesPolicy, i.PrefillFromPatient, i.ReadOnlyIfPrefill,
                i.SelectOptionsJson, i.CodingJson)).ToList(),
            form.SpecialtyTagsJson, isActive, isPreview);
    }

    private async Task<FormPackageFormDto> MapPackageFormAsync(FormDefinition form, FormChannelPointer? ptr, CancellationToken ct)
    {
        var sectionCodeById = form.Sections.ToDictionary(s => s.Id, s => s.Code);
        int? activeVer = null, previewVer = null;
        if (ptr?.ActiveFormDefinitionId is Guid aid)
            activeVer = (await clinical.GetDefinitionAsync(aid, false, ct))?.Version;
        if (ptr?.PreviewFormDefinitionId is Guid pid)
            previewVer = (await clinical.GetDefinitionAsync(pid, false, ct))?.Version;

        return new FormPackageFormDto(
            form.Code, form.Title, form.Version, form.Status.ToString().ToLowerInvariant(), form.SortOrder, form.WarningText,
            form.TargetAudienceJson,
            form.Sections.OrderBy(s => s.SortOrder)
                .Select(s => new FormPackageSectionDto(s.Code, s.Title, s.SortOrder, s.TimeWindowHint, s.GuideText)).ToList(),
            form.Items.OrderBy(i => i.SortOrder).Select(i => new FormPackageItemDto(
                sectionCodeById.GetValueOrDefault(i.SectionId, ""),
                i.Code, i.LabelFa, i.InputType, i.Required, i.SortOrder,
                i.VisibilityRulesJson, i.HelpText, i.NotesPolicy, i.PrefillFromPatient,
                i.ReadOnlyIfPrefill, i.SelectOptionsJson, i.CodingJson)).ToList(),
            form.SpecialtyTagsJson,
            new FormPackageChannelDto(activeVer, previewVer));
    }

    private async Task<(bool IsActive, bool IsPreview)> ChannelFlagsAsync(FormDefinition form, CancellationToken ct)
    {
        var ptr = await channels.GetAsync(form.ClinicId, FormKind.Clinical, form.Code, ct);
        return (ptr?.ActiveFormDefinitionId == form.Id, ptr?.PreviewFormDefinitionId == form.Id);
    }

    private async Task EnsurePointerAsync(
        Guid clinicId, string code, Guid? previewId, Guid? activeId, CancellationToken ct)
    {
        var ptr = await channels.GetAsync(clinicId, FormKind.Clinical, code, ct);
        if (ptr is null)
        {
            ptr = new FormChannelPointer
            {
                ClinicId = clinicId,
                Kind = FormKind.Clinical,
                Code = code,
                PreviewFormDefinitionId = previewId,
                ActiveFormDefinitionId = activeId
            };
            await channels.AddAsync(ptr, ct);
            return;
        }

        if (previewId is Guid p) ptr.PreviewFormDefinitionId = p;
        if (activeId is Guid a) ptr.ActiveFormDefinitionId = a;
        ptr.UpdatedAt = DateTime.UtcNow;
    }

    private async Task PromoteActiveAsync(FormDefinition form, CancellationToken ct)
    {
        var siblings = await clinical.ListVersionsByCodeAsync(form.ClinicId, form.Code, false, ct);
        foreach (var s in siblings.Where(x => x.Id != form.Id && x.Status == FormPublishStatus.Published))
        {
            s.Status = FormPublishStatus.Archived;
            s.UpdatedAt = DateTime.UtcNow;
        }

        var ptr = await channels.GetAsync(form.ClinicId, FormKind.Clinical, form.Code, ct);
        if (ptr is null)
        {
            await channels.AddAsync(new FormChannelPointer
            {
                ClinicId = form.ClinicId,
                Kind = FormKind.Clinical,
                Code = form.Code,
                ActiveFormDefinitionId = form.Id,
                PreviewFormDefinitionId = form.Id
            }, ct);
        }
        else
        {
            ptr.ActiveFormDefinitionId = form.Id;
            ptr.UpdatedAt = DateTime.UtcNow;
        }
    }

    private static FormDefinition CloneDefinition(FormDefinition source, int nextVersion)
    {
        var fork = new FormDefinition
        {
            ClinicId = source.ClinicId,
            Code = source.Code,
            Title = source.Title,
            Version = nextVersion,
            Status = FormPublishStatus.Draft,
            SortOrder = source.SortOrder,
            WarningText = source.WarningText,
            TargetAudienceJson = source.TargetAudienceJson,
            Kind = FormKind.Clinical,
            OwnerScope = FormOwnerScope.Clinic,
            OwnerUserId = null,
            SpecialtyTagsJson = source.SpecialtyTagsJson
        };
        var sectionMap = new Dictionary<Guid, FormSection>();
        foreach (var s in source.Sections.OrderBy(x => x.SortOrder))
        {
            var ns = new FormSection
            {
                FormId = fork.Id,
                Code = s.Code,
                Title = s.Title,
                SortOrder = s.SortOrder,
                TimeWindowHint = s.TimeWindowHint,
                GuideText = s.GuideText
            };
            fork.Sections.Add(ns);
            sectionMap[s.Id] = ns;
        }
        foreach (var i in source.Items.OrderBy(x => x.SortOrder))
        {
            if (!sectionMap.TryGetValue(i.SectionId, out var sec)) continue;
            fork.Items.Add(new FormItem
            {
                FormId = fork.Id,
                SectionId = sec.Id,
                Code = i.Code,
                LabelFa = i.LabelFa,
                InputType = i.InputType,
                Required = i.Required,
                SortOrder = i.SortOrder,
                VisibilityRulesJson = i.VisibilityRulesJson,
                HelpText = i.HelpText,
                NotesPolicy = i.NotesPolicy,
                PrefillFromPatient = i.PrefillFromPatient,
                ReadOnlyIfPrefill = i.ReadOnlyIfPrefill,
                SelectOptionsJson = i.SelectOptionsJson,
                CodingJson = i.CodingJson
            });
        }
        return fork;
    }

    private async Task EnqueueClinicalSummariesForFormSafeAsync(Guid formId, CancellationToken ct)
    {
        try
        {
            var ids = await clinical.ListResponseIdsByFormIdAsync(formId, ct);
            foreach (var id in ids)
                chartReadModelQueue.EnqueueClinicalSummaryRebuild(id);
        }
        catch
        {
            // صف نباید Publish/ساختار را بشکند
        }
    }

    private static void EnsureDraftMutable(FormDefinition form)
    {
        if (form.Status != FormPublishStatus.Draft)
            throw new InvalidOperationException("نسخهٔ منتشر/آرشیو قفل است؛ ابتدا Fork بزنید.");
    }

    private static ClinicalVisitDto MapVisit(ClinicalVisit v) =>
        new(v.Id, v.ClinicId, v.PatientId, v.OpenedByUserId, v.OpenedAt, v.ClosedAt,
            v.ExternalHisReceptionId, v.HisInsuranceExternalId);

    private static ClinicalResponseDto MapResponse(FormResponse r) => new(
        r.Id, r.PatientId, r.FormId, r.FormCode, r.AuthorUserId!.Value, r.VisitId!.Value,
        r.Status.ToString(), r.SubmittedAt,
        r.Answers.Select(a => new FormAnswerInput(a.ItemCode, a.ValueCode, a.ValueRaw, a.Notes, a.SkippedByRule)).ToList(),
        r.IncludeAudienceHidden);

    /// <summary>تگ خالی یا [] = عمومی (همه تخصص‌ها match). تگ‌دار فقط با کد پزشک هم‌پوشان.</summary>
    public static bool MatchesSpecialty(string? doctorSpecialtyCode, string? specialtyTagsJson)
    {
        var tags = ParseSpecialtyTags(specialtyTagsJson);
        if (tags.Count == 0) return true;
        if (string.IsNullOrWhiteSpace(doctorSpecialtyCode)) return false;
        return tags.Contains(doctorSpecialtyCode.Trim(), StringComparer.OrdinalIgnoreCase);
    }

    private static List<string> ParseSpecialtyTags(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json == "[]" || json == "null")
            return [];
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return [];
            return doc.RootElement.EnumerateArray()
                .Select(x => x.GetString()?.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Cast<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string? NormalizeSpecialtyTagsJson(string? json)
    {
        var tags = ParseSpecialtyTags(json);
        return tags.Count == 0 ? null : JsonSerializer.Serialize(tags);
    }
}
