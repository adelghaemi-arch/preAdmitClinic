/*
 File: backend/src/Nabz.Infrastructure/Services/ClinicalFormService.cs
 Description: فرم بالینی — visit، صف تخصص‌نرم، override مخاطب، hydrate، import seed
 Parent Dependencies: IClinicalFormRepository, IUserRepository, FormAudienceEvaluator, FormConceptCoding
 */

using System.Text.Json;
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
    IPatientRepository patients,
    IUserRepository users,
    IUnitOfWork uow) : IClinicalFormService
{
    public async Task<ClinicalFormSummaryDto> UpsertDefinitionAsync(
        Guid clinicId, Guid actingUserId, bool asClinicAdmin,
        Guid? formId, string code, string title, string? warningText, string targetAudienceJson,
        int? sortOrder, string? specialtyTagsJson = null, CancellationToken ct = default)
    {
        var normalizedCode = code.Trim();
        // فرم کلینیک بالینی نباید کد پرسشنامهٔ پیش‌پذیرش را بدزدد (پیام واضح قبل از خطای ایندکس)
        if (asClinicAdmin || formId is null)
        {
            var collision = await preAdmitForms.GetByClinicAndCodeAsync(clinicId, normalizedCode, includeStructure: false, ct);
            if (collision is not null && (formId is null || collision.Id != formId))
                throw new InvalidOperationException(
                    $"کد «{normalizedCode}» برای فرم پیش‌پذیرش رزرو است؛ برای فرم بالینی کد دیگری بگذارید.");
        }

        FormDefinition form;
        if (formId is Guid id)
        {
            form = await clinical.GetDefinitionAsync(id, includeStructure: false, ct)
                ?? throw new InvalidOperationException("فرم بالینی یافت نشد.");
            EnsureCanMutate(form, actingUserId, asClinicAdmin);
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
            form = new FormDefinition
            {
                ClinicId = clinicId,
                Code = normalizedCode,
                Title = title,
                WarningText = warningText,
                TargetAudienceJson = targetAudienceJson ?? "{}",
                Status = FormPublishStatus.Draft,
                Kind = FormKind.Clinical,
                OwnerScope = asClinicAdmin ? FormOwnerScope.Clinic : FormOwnerScope.Specialist,
                OwnerUserId = asClinicAdmin ? null : actingUserId,
                SortOrder = sortOrder ?? 100,
                SpecialtyTagsJson = NormalizeSpecialtyTagsJson(specialtyTagsJson)
            };
            await clinical.AddDefinitionAsync(form, ct);
        }

        await uow.SaveChangesAsync(ct);
        return MapSummary(form);
    }

    public async Task UpsertStructureAsync(
        Guid formId, Guid actingUserId, bool asClinicAdmin,
        IReadOnlyList<FormSectionUpsert> sections, IReadOnlyList<FormItemUpsert> items, CancellationToken ct = default)
    {
        var form = await clinical.GetDefinitionAsync(formId, includeStructure: true, ct)
            ?? throw new InvalidOperationException("فرم بالینی یافت نشد.");
        EnsureCanMutate(form, actingUserId, asClinicAdmin);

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
    }

    public async Task PublishAsync(Guid formId, Guid actingUserId, bool asClinicAdmin, CancellationToken ct = default)
    {
        var form = await clinical.GetDefinitionAsync(formId, includeStructure: false, ct)
            ?? throw new InvalidOperationException("فرم بالینی یافت نشد.");
        EnsureCanMutate(form, actingUserId, asClinicAdmin);
        form.Status = FormPublishStatus.Published;
        form.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ClinicalFormSummaryDto>> ListDefinitionsAsync(
        Guid clinicId, Guid actingUserId, bool asClinicAdmin, CancellationToken ct = default)
    {
        var list = await clinical.ListClinicalCatalogAsync(
            clinicId,
            asClinicAdmin ? null : actingUserId,
            includePeerDrafts: asClinicAdmin,
            ct);
        return list.Select(MapSummary).ToList();
    }

    public async Task<ClinicalFormStructureDto?> GetStructureAsync(Guid formId, CancellationToken ct = default)
    {
        var form = await clinical.GetDefinitionAsync(formId, includeStructure: true, ct);
        return form is null ? null : MapStructure(form);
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

        var catalog = await clinical.ListClinicalCatalogAsync(clinicId, actingUserId, includePeerDrafts: false, ct);
        // صف فقط Published؛ draft خود پزشک هم در builder است نه صف بیمار
        var published = catalog.Where(f => f.Status == FormPublishStatus.Published).ToList();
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

        var response = await clinical.GetClinicalResponseAsync(patientId, formId, actingUserId, visitId, ct);
        if (response is null)
        {
            response = new FormResponse
            {
                PatientId = patientId,
                FormId = formId,
                FormCode = form.Code,
                Status = FormResponseStatus.Draft,
                AuthorUserId = actingUserId,
                VisitId = visitId,
                IncludeAudienceHidden = includeAudienceHidden ?? false
            };
            await clinical.AddResponseAsync(response, ct);
        }
        else if (includeAudienceHidden is bool flag)
        {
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
                prefill.Add(new FormAnswerInput(item.Code, cv.ValueCode, cv.ValueRaw, cv.Notes, false));
                answerMap[item.Code] = cv.ValueCode ?? cv.ValueRaw;
                continue;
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
            MapStructure(form),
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
        if (package.Forms is null || package.Forms.Count == 0)
            throw new InvalidOperationException("بسته خالی است.");

        var codes = new List<string>();
        foreach (var pf in package.Forms)
        {
            ValidateClinicalPackageForm(pf);
            var collision = await preAdmitForms.GetByClinicAndCodeAsync(clinicId, pf.Code.Trim(), includeStructure: false, ct);
            if (collision is not null)
                throw new InvalidOperationException(
                    $"کد «{pf.Code}» برای فرم پیش‌پذیرش رزرو است؛ برای فرم بالینی کد دیگری بگذارید.");

            var existing = await clinical.GetByClinicAndCodeAsync(clinicId, pf.Code.Trim(), includeStructure: true, ct);
            FormDefinition form;
            if (existing is null)
            {
                form = new FormDefinition
                {
                    ClinicId = clinicId,
                    Code = pf.Code.Trim(),
                    Title = pf.Title.Trim(),
                    Version = pf.Version > 0 ? pf.Version : 1,
                    SortOrder = pf.SortOrder,
                    WarningText = pf.WarningText,
                    TargetAudienceJson = string.IsNullOrWhiteSpace(pf.TargetAudienceJson) ? "{}" : pf.TargetAudienceJson,
                    Status = string.Equals(pf.Status, "published", StringComparison.OrdinalIgnoreCase)
                        ? FormPublishStatus.Published
                        : FormPublishStatus.Draft,
                    Kind = FormKind.Clinical,
                    OwnerScope = FormOwnerScope.Clinic,
                    OwnerUserId = null,
                    SpecialtyTagsJson = NormalizeSpecialtyTagsJson(pf.SpecialtyTagsJson)
                };
                AttachPackageStructure(form, pf);
                await clinical.AddDefinitionAsync(form, ct);
                await uow.SaveChangesAsync(ct);
            }
            else
            {
                form = existing;
                form.Title = pf.Title.Trim();
                form.Version = pf.Version > 0 ? pf.Version : form.Version;
                form.SortOrder = pf.SortOrder;
                form.WarningText = pf.WarningText;
                form.TargetAudienceJson = string.IsNullOrWhiteSpace(pf.TargetAudienceJson) ? "{}" : pf.TargetAudienceJson;
                form.SpecialtyTagsJson = NormalizeSpecialtyTagsJson(pf.SpecialtyTagsJson);
                form.UpdatedAt = DateTime.UtcNow;
                if (string.Equals(pf.Status, "published", StringComparison.OrdinalIgnoreCase))
                    form.Status = FormPublishStatus.Published;

                // seed سیستم: بدون گیت مالک؛ ساختار را مستقیم upsert می‌کنیم
                await UpsertStructureAsync(
                    form.Id,
                    actingUserId: Guid.Empty,
                    asClinicAdmin: true,
                    pf.Sections.Select(s => new FormSectionUpsert(null, s.Code, s.Title, s.SortOrder, s.GuideText)).ToList(),
                    pf.Items.Select(i => new FormItemUpsert(
                        null, i.SectionCode, i.Code, i.LabelFa, i.InputType, i.Required, i.SortOrder,
                        i.VisibilityRulesJson, i.HelpText, i.SelectOptionsJson, i.CodingJson)).ToList(),
                    ct);

                form = await clinical.GetByClinicAndCodeAsync(clinicId, pf.Code.Trim(), includeStructure: true, ct)
                    ?? throw new InvalidOperationException("فرم بالینی پس از import یافت نشد.");
                foreach (var i in pf.Items)
                {
                    var entity = form.Items.FirstOrDefault(x => x.Code == i.Code);
                    if (entity is null) continue;
                    entity.NotesPolicy = string.IsNullOrWhiteSpace(i.NotesPolicy) ? "never" : i.NotesPolicy;
                    entity.PrefillFromPatient = i.PrefillFromPatient;
                    entity.ReadOnlyIfPrefill = i.ReadOnlyIfPrefill;
                    entity.UpdatedAt = DateTime.UtcNow;
                }
                foreach (var s in pf.Sections)
                {
                    var sec = form.Sections.FirstOrDefault(x => x.Code == s.Code);
                    if (sec is null) continue;
                    sec.TimeWindowHint = s.TimeWindowHint;
                    sec.UpdatedAt = DateTime.UtcNow;
                }
                await uow.SaveChangesAsync(ct);
            }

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

    private static void EnsureCanMutate(FormDefinition form, Guid actingUserId, bool asClinicAdmin)
    {
        if (form.Kind != FormKind.Clinical)
            throw new InvalidOperationException("فقط فرم بالینی از این سرویس قابل ویرایش است.");

        if (form.OwnerScope == FormOwnerScope.Clinic)
        {
            if (!asClinicAdmin)
                throw new UnauthorizedAccessException("فقط ادمین کلینیک می‌تواند فرم بالینی کلینیک را ویرایش کند.");
            return;
        }

        // فرم اختصاصی پزشک — حتی Admin کلینیک جایگزین evidence نوشتنی Specialist نمی‌شود
        if (form.OwnerUserId != actingUserId)
            throw new UnauthorizedAccessException("فقط مالک فرم اختصاصی مجاز به ویرایش است.");
    }

    private static ClinicalFormSummaryDto MapSummary(FormDefinition f) => new(
        f.Id, f.Code, f.Title, f.Status.ToString(), f.Version,
        f.OwnerScope.ToString(), f.OwnerUserId, f.SortOrder, f.TargetAudienceJson, f.SpecialtyTagsJson);

    private static ClinicalFormStructureDto MapStructure(FormDefinition form) => new(
        form.Id, form.Code, form.Title, form.Status.ToString(), form.Version,
        form.OwnerScope.ToString(), form.OwnerUserId, form.TargetAudienceJson, form.WarningText,
        form.Sections.OrderBy(s => s.SortOrder).Select(s => new FormSectionDto(s.Id, s.Code, s.Title, s.SortOrder, s.GuideText)).ToList(),
        form.Items.OrderBy(i => i.SortOrder).Select(i => new FormItemDto(
            i.Id, i.SectionId, i.Code, i.LabelFa, i.InputType, i.Required, i.SortOrder,
            i.VisibilityRulesJson, i.HelpText, i.NotesPolicy, i.PrefillFromPatient, i.ReadOnlyIfPrefill,
            i.SelectOptionsJson, i.CodingJson)).ToList(),
        form.SpecialtyTagsJson);

    private static ClinicalVisitDto MapVisit(ClinicalVisit v) =>
        new(v.Id, v.ClinicId, v.PatientId, v.OpenedByUserId, v.OpenedAt, v.ClosedAt);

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
