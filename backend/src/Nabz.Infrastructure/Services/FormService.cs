/*
 File: backend/src/Nabz.Infrastructure/Services/FormService.cs
 Description: تعریف/انتشار/نسخه‌بندی کانال Active-Preview؛ upsert پاسخ؛ package schemaVersion 3
 Parent Dependencies: IFormRepository, IFormChannelPointerRepository, FormAudienceEvaluator
 */

using System.Globalization;
using System.Text.Json;
using Nabz.Application.Abstractions;
using Nabz.Application.Identity;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Application.Patients;
using Nabz.Application.Time;
using Nabz.Domain.Entities;
using Nabz.Domain.Enums;
using Nabz.Infrastructure.Forms;

namespace Nabz.Infrastructure.Services;

public sealed class FormService(
    IFormRepository forms,
    IFormChannelPointerRepository channels,
    IPatientRepository patients,
    IPatientProfileRevisionRepository profileRevisions,
    IUserRepository users,
    IContractRepository contracts,
    IContractScheduleService contractSchedule,
    IChartReadModelQueue chartReadModelQueue,
    IUnitOfWork uow) : IFormService
{
    public const int PackageSchemaVersion = 3;

    public async Task<FormSummaryDto> UpsertFormAsync(Guid clinicId, Guid? formId, string code, string title, string? warningText, string targetAudienceJson, CancellationToken ct = default)
    {
        FormDefinition form;
        if (formId is Guid id)
        {
            form = await forms.GetByIdAsync(id, includeStructure: false, ct)
                ?? throw new InvalidOperationException("فرم یافت نشد.");
            EnsurePreAdmit(form);
            EnsureDraftMutable(form);
            form.Title = title;
            form.WarningText = warningText;
            form.TargetAudienceJson = targetAudienceJson ?? "{}";
            form.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            var normalized = code.Trim();
            var maxVer = await forms.GetMaxVersionAsync(clinicId, FormKind.PreAdmit, normalized, ct);
            form = new FormDefinition
            {
                ClinicId = clinicId,
                Code = normalized,
                Title = title,
                Version = maxVer + 1,
                WarningText = warningText,
                TargetAudienceJson = targetAudienceJson ?? "{}",
                Status = FormPublishStatus.Draft,
                Kind = FormKind.PreAdmit,
                OwnerScope = FormOwnerScope.Clinic,
                OwnerUserId = null
            };
            await forms.AddAsync(form, ct);
            await EnsurePointerAsync(clinicId, FormKind.PreAdmit, normalized, previewId: form.Id, activeId: null, ct);
        }
        await uow.SaveChangesAsync(ct);
        return await MapSummaryAsync(form, ct);
    }

    public async Task PublishFormAsync(Guid formId, bool setActive = true, CancellationToken ct = default)
    {
        var form = await forms.GetByIdAsync(formId, includeStructure: false, ct)
            ?? throw new InvalidOperationException("فرم یافت نشد.");
        EnsurePreAdmit(form);
        if (form.Status != FormPublishStatus.Draft)
            throw new InvalidOperationException("فقط نسخهٔ Draft قابل انتشار است.");
        form.Status = FormPublishStatus.Published;
        form.UpdatedAt = DateTime.UtcNow;

        if (setActive)
            await PromoteActiveAsync(form, ct);
        else
            await EnsurePointerAsync(form.ClinicId, FormKind.PreAdmit, form.Code, previewId: form.Id, activeId: null, ct);

        await uow.SaveChangesAsync(ct);
    }

    public async Task<FormSummaryDto> ForkFormAsync(Guid formId, CancellationToken ct = default)
    {
        var source = await forms.GetByIdAsync(formId, includeStructure: true, ct)
            ?? throw new InvalidOperationException("فرم یافت نشد.");
        EnsurePreAdmit(source);
        var next = await forms.GetMaxVersionAsync(source.ClinicId, FormKind.PreAdmit, source.Code, ct) + 1;
        var fork = CloneDefinition(source, next);
        await forms.AddAsync(fork, ct);
        await EnsurePointerAsync(source.ClinicId, FormKind.PreAdmit, source.Code, previewId: fork.Id, activeId: null, ct);
        await uow.SaveChangesAsync(ct);
        return await MapSummaryAsync(fork, ct);
    }

    public async Task SetChannelAsync(Guid clinicId, string code, Guid? activeFormId, Guid? previewFormId, CancellationToken ct = default)
    {
        var normalized = code.Trim();
        if (activeFormId is Guid aid)
        {
            var active = await forms.GetByIdAsync(aid, includeStructure: false, ct)
                ?? throw new InvalidOperationException("فرم Active یافت نشد.");
            EnsurePreAdmit(active);
            if (active.ClinicId != clinicId || !string.Equals(active.Code, normalized, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("فرم Active با کد/کلینیک هم‌خوان نیست.");
            if (active.Status != FormPublishStatus.Published)
                throw new InvalidOperationException("فقط نسخهٔ Published می‌تواند Active شود.");
            await PromoteActiveAsync(active, ct);
        }

        if (previewFormId is Guid pid)
        {
            var preview = await forms.GetByIdAsync(pid, includeStructure: false, ct)
                ?? throw new InvalidOperationException("فرم Preview یافت نشد.");
            EnsurePreAdmit(preview);
            if (preview.ClinicId != clinicId || !string.Equals(preview.Code, normalized, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("فرم Preview با کد/کلینیک هم‌خوان نیست.");
            var ptr = await channels.GetAsync(clinicId, FormKind.PreAdmit, normalized, ct)
                ?? throw new InvalidOperationException("کانال فرم یافت نشد.");
            ptr.PreviewFormDefinitionId = pid;
            ptr.UpdatedAt = DateTime.UtcNow;
        }

        await uow.SaveChangesAsync(ct);
    }

    public async Task<FormChannelDto?> GetChannelAsync(Guid clinicId, string code, CancellationToken ct = default)
    {
        var ptr = await channels.GetAsync(clinicId, FormKind.PreAdmit, code.Trim(), ct);
        if (ptr is null) return null;
        int? activeVer = null, previewVer = null;
        if (ptr.ActiveFormDefinitionId is Guid aid)
        {
            var f = await forms.GetByIdAsync(aid, includeStructure: false, ct);
            activeVer = f?.Version;
        }
        if (ptr.PreviewFormDefinitionId is Guid pid)
        {
            var f = await forms.GetByIdAsync(pid, includeStructure: false, ct);
            previewVer = f?.Version;
        }
        return new FormChannelDto(ptr.Code, ptr.ActiveFormDefinitionId, activeVer, ptr.PreviewFormDefinitionId, previewVer);
    }

    public async Task ReorderItemsAsync(Guid formId, IReadOnlyList<(Guid ItemId, int SortOrder)> orders, CancellationToken ct = default)
    {
        var form = await forms.GetByIdAsync(formId, includeStructure: true, ct)
            ?? throw new InvalidOperationException("فرم یافت نشد.");
        EnsurePreAdmit(form);
        EnsureDraftMutable(form);
        foreach (var (itemId, sort) in orders)
        {
            var item = form.Items.FirstOrDefault(i => i.Id == itemId);
            if (item is null) continue;
            item.SortOrder = sort;
            item.UpdatedAt = DateTime.UtcNow;
        }
        form.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
    }

    public async Task UpsertStructureAsync(Guid formId, IReadOnlyList<FormSectionUpsert> sections, IReadOnlyList<FormItemUpsert> items, CancellationToken ct = default)
    {
        var form = await forms.GetByIdAsync(formId, includeStructure: true, ct)
            ?? throw new InvalidOperationException("فرم یافت نشد.");
        EnsurePreAdmit(form);
        EnsureDraftMutable(form);

        // Guid سمت کلاینت است — یک SaveChanges کافی است؛ save میانی + reload باعث concurrency می‌شود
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

    public async Task<IReadOnlyList<FormSummaryDto>> ListFormsAsync(Guid clinicId, FormChannel? channel = null, CancellationToken ct = default)
    {
        if (channel is FormChannel ch)
        {
            var list = await forms.ListChannelFormsAsync(clinicId, FormKind.PreAdmit, ch, includeStructure: false, ct);
            var result = new List<FormSummaryDto>();
            foreach (var f in list)
                result.Add(await MapSummaryAsync(f, ct));
            return result;
        }

        var all = await forms.ListByClinicAsync(clinicId, FormKind.PreAdmit, ct);
        var summaries = new List<FormSummaryDto>();
        foreach (var f in all)
            summaries.Add(await MapSummaryAsync(f, ct));
        return summaries;
    }

    public async Task<IReadOnlyList<FormSummaryDto>> ListVersionsAsync(Guid clinicId, string code, CancellationToken ct = default)
    {
        var list = await forms.ListVersionsByCodeAsync(clinicId, FormKind.PreAdmit, code.Trim(), includeStructure: false, ct);
        var result = new List<FormSummaryDto>();
        foreach (var f in list)
            result.Add(await MapSummaryAsync(f, ct));
        return result;
    }

    public async Task<FormStructureDto?> GetStructureAsync(Guid formId, CancellationToken ct = default)
    {
        var form = await forms.GetByIdAsync(formId, includeStructure: true, ct);
        if (form is null || form.Kind != FormKind.PreAdmit) return null;
        return await MapStructureAsync(form, ct);
    }

    public async Task<IReadOnlyList<FormStructureDto>> ListStructuresAsync(
        Guid clinicId, FormChannel channel = FormChannel.Active, CancellationToken ct = default)
    {
        var list = await forms.ListChannelFormsAsync(clinicId, FormKind.PreAdmit, channel, includeStructure: true, ct);
        var result = new List<FormStructureDto>();
        foreach (var f in list)
            result.Add(await MapStructureAsync(f, ct));
        return result;
    }

    public async Task ApplyStructureFromPackageFormAsync(Guid formId, FormPackageFormDto packageForm, CancellationToken ct = default)
    {
        ValidatePackageForm(packageForm);
        var form = await forms.GetByIdAsync(formId, includeStructure: true, ct)
            ?? throw new InvalidOperationException("فرم یافت نشد.");
        EnsurePreAdmit(form);
        EnsureDraftMutable(form);
        form.Title = packageForm.Title.Trim();
        form.SortOrder = packageForm.SortOrder;
        form.WarningText = packageForm.WarningText;
        form.TargetAudienceJson = string.IsNullOrWhiteSpace(packageForm.TargetAudienceJson) ? "{}" : packageForm.TargetAudienceJson;
        form.UpdatedAt = DateTime.UtcNow;

        // جایگزینی کامل ساختار Draft از سند JSON
        form.Items.Clear();
        form.Sections.Clear();
        AttachPackageStructure(form, packageForm);
        await uow.SaveChangesAsync(ct);
    }

    public async Task<FormPackageDto> ExportPackageAsync(Guid clinicId, CancellationToken ct = default)
    {
        var list = await forms.ListChannelFormsAsync(clinicId, FormKind.PreAdmit, FormChannel.Active, includeStructure: true, ct);
        var ptrs = await channels.ListByClinicAsync(clinicId, FormKind.PreAdmit, ct);
        var mapped = new List<FormPackageFormDto>();
        foreach (var form in list)
        {
            var ptr = ptrs.FirstOrDefault(p => string.Equals(p.Code, form.Code, StringComparison.OrdinalIgnoreCase));
            mapped.Add(await MapPackageFormAsync(form, ptr, ct));
        }
        return new FormPackageDto(PackageSchemaVersion, mapped);
    }

    public async Task<FormPackageImportResult> ImportPackageAsync(Guid clinicId, FormPackageDto package, CancellationToken ct = default)
    {
        if (package.SchemaVersion != PackageSchemaVersion && package.SchemaVersion != 2)
            throw new InvalidOperationException($"schemaVersion پشتیبانی‌نشده: {package.SchemaVersion}");
        if (package.Forms is null || package.Forms.Count == 0)
            throw new InvalidOperationException("بسته خالی است.");

        var codes = new List<string>();
        foreach (var pf in package.Forms)
        {
            ValidatePackageForm(pf);
            var code = pf.Code.Trim();
            var maxVer = await forms.GetMaxVersionAsync(clinicId, FormKind.PreAdmit, code, ct);
            var version = pf.Version > maxVer ? pf.Version : maxVer + 1;
            var status = string.Equals(pf.Status, "published", StringComparison.OrdinalIgnoreCase)
                ? FormPublishStatus.Published
                : FormPublishStatus.Draft;

            // insert-only — هیچ mutate روی نسخهٔ قبلی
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
                Kind = FormKind.PreAdmit,
                OwnerScope = FormOwnerScope.Clinic,
                OwnerUserId = null
            };
            AttachPackageStructure(form, pf);
            await forms.AddAsync(form, ct);
            await uow.SaveChangesAsync(ct);

            Guid? activeId = status == FormPublishStatus.Published ? form.Id : null;
            Guid? previewId = form.Id;
            if (pf.Channel?.ActiveVersion is int av)
            {
                var match = (await forms.ListVersionsByCodeAsync(clinicId, FormKind.PreAdmit, code, false, ct))
                    .FirstOrDefault(x => x.Version == av && x.Status == FormPublishStatus.Published);
                if (match is not null) activeId = match.Id;
            }
            if (pf.Channel?.PreviewVersion is int pv)
            {
                var match = (await forms.ListVersionsByCodeAsync(clinicId, FormKind.PreAdmit, code, false, ct))
                    .FirstOrDefault(x => x.Version == pv);
                if (match is not null) previewId = match.Id;
            }

            if (activeId is Guid aid)
            {
                var activeForm = await forms.GetByIdAsync(aid, false, ct)
                    ?? throw new InvalidOperationException("Active پس از import یافت نشد.");
                await PromoteActiveAsync(activeForm, ct);
            }
            await EnsurePointerAsync(clinicId, FormKind.PreAdmit, code, previewId, activeId: null, ct);
            if (activeId is Guid a2)
            {
                var ptr = await channels.GetAsync(clinicId, FormKind.PreAdmit, code, ct);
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

    public async Task<byte[]> ExportPackageExcelAsync(Guid clinicId, CancellationToken ct = default)
    {
        var package = await ExportPackageAsync(clinicId, ct);
        return FormPackageExcel.ToExcel(package);
    }

    public async Task<FormPackageImportResult> ImportPackageExcelAsync(Guid clinicId, Stream excelStream, CancellationToken ct = default)
    {
        var package = FormPackageExcel.FromExcel(excelStream);
        return await ImportPackageAsync(clinicId, package, ct);
    }

    /// <summary>اتصال بخش/آیتم بسته به فرم تازه (قبل از اولین SaveChanges).</summary>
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

    private static void ApplyPackageItemMeta(FormDefinition form, FormPackageFormDto pf)
    {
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
    }

    private static void ValidatePackageForm(FormPackageFormDto pf)
    {
        if (string.IsNullOrWhiteSpace(pf.Code) || string.IsNullOrWhiteSpace(pf.Title))
            throw new InvalidOperationException("کد و عنوان فرم الزامی است.");
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(pf.TargetAudienceJson) ? "{}" : pf.TargetAudienceJson);
            if (doc.RootElement.TryGetProperty("gender", out var g))
            {
                var gender = g.GetString();
                if (!string.IsNullOrWhiteSpace(gender) &&
                    gender is not ("مرد" or "زن" or "همه"))
                    throw new InvalidOperationException($"جنسیت مخاطب نامعتبر: {gender}");
            }
        }
        catch (JsonException)
        {
            throw new InvalidOperationException($"TargetAudienceJson نامعتبر برای فرم {pf.Code}");
        }

        foreach (var item in pf.Items)
        {
            try
            {
                using var rules = JsonDocument.Parse(string.IsNullOrWhiteSpace(item.VisibilityRulesJson) ? "[]" : item.VisibilityRulesJson);
                if (rules.RootElement.ValueKind != JsonValueKind.Array)
                    throw new InvalidOperationException($"visibilityRules باید آرایه باشد: {item.Code}");
                foreach (var rule in rules.RootElement.EnumerateArray())
                {
                    if (!rule.TryGetProperty("field", out var fieldEl)) continue;
                    var field = fieldEl.GetString();
                    if (field is not ("maritalStatus" or "age" or "gender"))
                        throw new InvalidOperationException($"field ناشناخته در {item.Code}: {field}");
                    var op = rule.TryGetProperty("op", out var opEl) ? opEl.GetString() : null;
                    if (op is not ("eq" or "in" or "gte" or "lte"))
                        throw new InvalidOperationException($"op ناشناخته در {item.Code}: {op}");
                }
            }
            catch (JsonException)
            {
                throw new InvalidOperationException($"VisibilityRulesJson نامعتبر: {item.Code}");
            }
        }
    }

    private async Task<FormPackageFormDto> MapPackageFormAsync(FormDefinition form, FormChannelPointer? ptr, CancellationToken ct)
    {
        var sectionCodeById = form.Sections.ToDictionary(s => s.Id, s => s.Code);
        int? activeVer = null, previewVer = null;
        if (ptr?.ActiveFormDefinitionId is Guid aid)
            activeVer = (await forms.GetByIdAsync(aid, false, ct))?.Version;
        if (ptr?.PreviewFormDefinitionId is Guid pid)
            previewVer = (await forms.GetByIdAsync(pid, false, ct))?.Version;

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

    public async Task<ResolvedFormDto> ResolveForPatientAsync(Guid formId, Guid patientId, CancellationToken ct = default)
    {
        var form = await forms.GetByIdAsync(formId, includeStructure: true, ct)
            ?? throw new InvalidOperationException("فرم یافت نشد.");
        EnsurePreAdmit(form);
        var patient = await patients.GetByIdAsync(patientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");

        if (!FormAudienceEvaluator.MatchesFormAudience(form, patient, out var reason))
            return new ResolvedFormDto(await MapStructureAsync(form, ct), reason, Array.Empty<string>());

        var answers = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var existing = await forms.GetResponseAsync(patientId, formId, ct);
        if (existing is not null)
        {
            foreach (var a in existing.Answers)
                answers[a.ItemCode] = a.ValueCode ?? a.ValueRaw;
        }

        var visible = form.Items
            .Where(i => FormAudienceEvaluator.IsItemVisible(i, patient, answers))
            .Select(i => i.Code)
            .ToList();
        return new ResolvedFormDto(await MapStructureAsync(form, ct), null, visible);
    }

    public async Task<FormResponseDto> SaveResponseAsync(Guid patientId, Guid formId, FormResponseStatus status, IReadOnlyList<FormAnswerInput> answers, Guid actingUserId, CancellationToken ct = default)
    {
        answers ??= Array.Empty<FormAnswerInput>();
        var patient = await patients.GetByIdAsync(patientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");
        // فقط مالک مستقیم پرونده می‌تواند پاسخ بنویسد
        if (patient.OwnerUserId != actingUserId)
            throw new UnauthorizedAccessException("فقط خود سلامتجو مجاز به ذخیره پرسشنامه است.");

        // پروندهٔ نشست Owner باید همان patientId باشد — جلوگیری از ذخیره روی Guid اشتباه کلاینت
        var owned = await patients.GetByOwnerUserIdAsync(actingUserId, ct);
        if (owned is not null && owned.Id != patientId)
            throw new UnauthorizedAccessException("شناسه پرونده با مالک نشست هم‌خوان نیست؛ صفحه را تازه کنید.");

        var form = await forms.GetByIdAsync(formId, includeStructure: true, ct)
            ?? throw new InvalidOperationException("فرم یافت نشد.");
        EnsurePreAdmit(form);
        if (form.Status != FormPublishStatus.Published && status == FormResponseStatus.Submitted)
            throw new InvalidOperationException("فرم منتشر نشده است.");
        // submit فقط روی نسخهٔ Active کانال
        if (status == FormResponseStatus.Submitted)
        {
            var active = await forms.ResolveByChannelAsync(form.ClinicId, FormKind.PreAdmit, form.Code, FormChannel.Active, false, ct);
            if (active is null || active.Id != form.Id)
                throw new InvalidOperationException("فقط نسخهٔ فعال فرم قابل ارسال است.");
        }

        // تاریخ تکمیل پرسشنامه فقط سرور؛ مقدار کلاینت دور ریخته می‌شود و فقط روی submit مهر می‌خورد
        answers = ApplyServerManagedFormDates(form, answers, stamp: status == FormResponseStatus.Submitted);

        if (status == FormResponseStatus.Submitted)
        {
            if (!FormAudienceEvaluator.MatchesFormAudience(form, patient, out var reason))
                throw new InvalidOperationException(reason ?? "فرم برای این بیمار مجاز نیست.");

            var answerMap = answers.ToDictionary(a => a.ItemCode, a => a.ValueCode ?? a.ValueRaw, StringComparer.OrdinalIgnoreCase);
            foreach (var item in form.Items)
            {
                if (IsFormDateItem(item)) continue;
                if (!FormAudienceEvaluator.IsItemVisible(item, patient, answerMap)) continue;
                if (!item.Required) continue;
                if (!answerMap.TryGetValue(item.Code, out var val) || string.IsNullOrWhiteSpace(val))
                    throw new InvalidOperationException($"پاسخ الزامی برای «{item.LabelFa}» تکمیل نشده است.");
                // JSON آدرس سکونت نباید فقط با trim قبول شود
                if (string.Equals(item.InputType, "residence_address", StringComparison.OrdinalIgnoreCase) &&
                    !ResidenceAddressParser.TryParse(val, out _, out var residenceErr))
                    throw new InvalidOperationException(residenceErr ?? $"پاسخ الزامی برای «{item.LabelFa}» تکمیل نشده است.");
            }
        }

        var response = await forms.GetResponseAsync(patientId, formId, ct);
        if (response is null)
        {
            response = new FormResponse
            {
                PatientId = patientId,
                FormId = formId,
                FormCode = form.Code,
                FormVersion = form.Version,
                Status = FormResponseStatus.Draft
            };
            await forms.AddResponseAsync(response, ct);
        }
        else
        {
            response.FormVersion = form.Version;
        }

        // draft و submit: هر ItemCode موجود → update؛ جدید → insert (مخلوط در یک درخواست مجاز)
        await UpsertAnswersAsync(response, answers, ct);

        if (status == FormResponseStatus.Submitted)
        {
            // فقط کدهای غایب از payload کامل prune — نه wipe+reinsert
            var keep = new HashSet<string>(answers.Select(a => a.ItemCode), StringComparer.OrdinalIgnoreCase);
            var extras = response.Answers.Where(a => !keep.Contains(a.ItemCode)).ToList();
            if (extras.Count > 0)
            {
                forms.RemoveAnswers(extras);
                foreach (var x in extras)
                    response.Answers.Remove(x);
            }
        }

        response.Status = status;
        response.UpdatedAt = DateTime.UtcNow;
        if (status == FormResponseStatus.Submitted)
            response.SubmittedAt = DateTime.UtcNow;

        // اول answers تا پوستهٔ خالی / شکست دموگرافیک Answers را خالی نگذارد
        await uow.SaveChangesAsync(ct);

        var needsSecondSave = false;
        var hasBaseDemographics = answers.Any(a =>
            a.ItemCode.EndsWith("_BASE_birthDate", StringComparison.OrdinalIgnoreCase)
            || a.ItemCode.EndsWith("_BASE_maritalStatus", StringComparison.OrdinalIgnoreCase)
            || a.ItemCode.EndsWith("_BASE_residence", StringComparison.OrdinalIgnoreCase));
        if (hasBaseDemographics)
        {
            var before = PatientProfileDiff.SnapshotDemographics(patient);
            ApplyDemographicsFromAnswers(patient, answers);
            var after = PatientProfileDiff.SnapshotDemographics(patient);
            var revSource = status == FormResponseStatus.Submitted ? "form_submit" : "form_draft";
            var revs = PatientProfileDiff.Build(patient.Id, actingUserId, revSource, before, after);
            if (revs.Count > 0)
                await profileRevisions.AddRangeAsync(revs, ct);
            patient.UpdatedAt = DateTime.UtcNow;
            if (patient.OwnerUserId is Guid ownerId && patient.Person.BirthDate is not null)
            {
                var owner = await users.GetByIdAsync(ownerId, ct);
                // تولد روی Person مشترک است؛ فقط زمان به‌روزرسانی User
                if (owner is not null && owner.PersonId == patient.PersonId)
                    owner.UpdatedAt = DateTime.UtcNow;
            }
            needsSecondSave = true;
        }

        if (status == FormResponseStatus.Submitted)
        {
            // chart shell باید دوباره ساخته شود
            await patients.DeleteChartReadModelAsync(patientId, ct);
            chartReadModelQueue.EnqueueRebuild(patientId);
            needsSecondSave = true;

            // Intake کامل فقط وقتی همهٔ فرم‌های Active مخاطب Submitted باشند
            var activeForms = await forms.ListChannelFormsAsync(patient.ClinicId, FormKind.PreAdmit, FormChannel.Active, false, ct);
            var pendingOther = false;
            foreach (var f in activeForms)
            {
                if (!FormAudienceEvaluator.MatchesFormAudience(f, patient, out _)) continue;
                if (f.Id == formId) continue;
                var other = await forms.GetResponseAsync(patientId, f.Id, ct);
                if (other is null || other.Status != FormResponseStatus.Submitted)
                {
                    pendingOther = true;
                    break;
                }
            }
            if (!pendingOther)
            {
                patient.IntakeCompleted = true;
                patient.IntakeCompletedAt = DateTime.UtcNow;
                patient.JourneyIntroSeen = true;
            }
            else
            {
                patient.IntakeCompleted = false;
                patient.IntakeCompletedAt = null;
            }
            needsSecondSave = true;
        }

        // پیشرفت رستر قرارداد از FormResponse — قبل از Save دوم تا یک تراکنش بماند
        if (await TrySyncLinkedMemberProgressAsync(patient, form, response, status, answers, ct))
            needsSecondSave = true;

        if (needsSecondSave)
            await uow.SaveChangesAsync(ct);

        // نوبت خودکار از سقف قرارداد — بعد از Save؛ شکست نباید submit را بشکند
        if (status == FormResponseStatus.Submitted
            && patient.IntakeCompleted
            && patient.LinkedContractMemberId is Guid placeMemberId)
        {
            try
            {
                await contractSchedule.TryPlaceUnscheduledMemberAsync(placeMemberId, ct);
            }
            catch
            {
                // نوبت‌دهی نباید پاسخ پیش‌پذیرش را fail کند
            }
        }

        return Map(response);
    }

    /// <summary>
    /// عضو لینک‌شده: درصد پیشرفت، Abandoned هنگام شروع draft، Completed با intake کامل.
    /// </summary>
    private async Task<bool> TrySyncLinkedMemberProgressAsync(
        Patient patient,
        FormDefinition form,
        FormResponse response,
        FormResponseStatus status,
        IReadOnlyList<FormAnswerInput> payloadAnswers,
        CancellationToken ct)
    {
        if (patient.LinkedContractMemberId is not Guid memberId)
            return false;
        var member = await contracts.GetMemberByIdAsync(memberId, ct);
        if (member is null)
            return false;

        var answerMap = response.Answers
            .GroupBy(a => a.ItemCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.Last().ValueCode ?? g.Last().ValueRaw,
                StringComparer.OrdinalIgnoreCase);

        var pct = ComputeFormProgressPct(form, patient, answerMap);
        var hasContent = response.Answers.Any(HasAnswerContent)
            || payloadAnswers.Any(a =>
                !string.IsNullOrWhiteSpace(a.ValueCode) || !string.IsNullOrWhiteSpace(a.ValueRaw));

        member.LastActivityAt = DateTime.UtcNow;
        member.UpdatedAt = DateTime.UtcNow;

        if (status == FormResponseStatus.Submitted && patient.IntakeCompleted)
        {
            member.OnboardingStage = OnboardingStage.Completed;
            member.ProfileProgressPct = 100;
            member.ProfileCompletedAt ??= DateTime.UtcNow;
            member.AbandonedAtStep = null;
            return true;
        }

        if (!hasContent && pct <= 0)
            return true;

        // شروع/ادامهٔ پر کردن — Completed را پایین نیاور
        if (member.OnboardingStage != OnboardingStage.Completed)
        {
            if (member.OnboardingStage is OnboardingStage.LoggedIn or OnboardingStage.LinkOpened
                or OnboardingStage.SmsSent or OnboardingStage.NotSent)
                member.OnboardingStage = OnboardingStage.Abandoned;

            member.ProfileProgressPct = Math.Clamp(pct, 0, 99);
            member.AbandonedAtStep = ResolveAbandonedStep(form, payloadAnswers) ?? member.AbandonedAtStep;
            member.ProfileCompletedAt = null;
        }

        return true;
    }

    private static bool HasAnswerContent(FormAnswer a)
    {
        if (a.SkippedByRule) return false;
        return !string.IsNullOrWhiteSpace(a.ValueCode) || !string.IsNullOrWhiteSpace(a.ValueRaw);
    }

    /// <summary>هم‌تراز overallProgress فرانت: آیتم‌های visible تکمیل‌شده.</summary>
    internal static int ComputeFormProgressPct(
        FormDefinition form,
        Patient patient,
        IReadOnlyDictionary<string, string?> answerMap)
    {
        var visible = form.Items
            .Where(i => FormAudienceEvaluator.IsItemVisible(i, patient, answerMap))
            .ToList();
        if (visible.Count == 0) return 0;
        var done = 0;
        foreach (var item in visible)
        {
            if (!answerMap.TryGetValue(item.Code, out var val) || string.IsNullOrWhiteSpace(val))
                continue;
            if (string.Equals(item.InputType, "residence_address", StringComparison.OrdinalIgnoreCase) &&
                !ResidenceAddressParser.TryParse(val, out _, out _))
                continue;
            done++;
        }
        return (int)Math.Round(100.0 * done / visible.Count);
    }

    private static string? ResolveAbandonedStep(FormDefinition form, IReadOnlyList<FormAnswerInput> answers)
    {
        if (answers.Count == 0) return null;
        var byCode = form.Items.ToDictionary(i => i.Code, StringComparer.OrdinalIgnoreCase);
        FormSection? lastSection = null;
        var lastOrder = -1;
        foreach (var a in answers)
        {
            if (string.IsNullOrWhiteSpace(a.ValueCode) && string.IsNullOrWhiteSpace(a.ValueRaw))
                continue;
            if (!byCode.TryGetValue(a.ItemCode, out var item)) continue;
            if (item.SortOrder < lastOrder) continue;
            lastOrder = item.SortOrder;
            lastSection = form.Sections.FirstOrDefault(s => s.Id == item.SectionId);
        }
        return lastSection?.Code ?? lastSection?.Title;
    }

    private static bool IsFormDateItem(FormItem item) =>
        item.Code.Contains("formDate", StringComparison.OrdinalIgnoreCase)
        // هم‌تراز FE: aiTags شامل formDate در CodingJson
        || (!string.IsNullOrEmpty(item.CodingJson)
            && item.CodingJson.Contains("\"formDate\"", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// formDate را از payload کلاینت حذف می‌کند؛ روی submit با روز مدنی ایران مهر می‌زند.
    /// </summary>
    private static IReadOnlyList<FormAnswerInput> ApplyServerManagedFormDates(
        FormDefinition form,
        IReadOnlyList<FormAnswerInput> answers,
        bool stamp)
    {
        var formDateCodes = form.Items
            .Where(IsFormDateItem)
            .Select(i => i.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (formDateCodes.Count == 0)
            return answers;

        var cleaned = answers
            .Where(a => !formDateCodes.Contains(a.ItemCode))
            .ToList();
        if (!stamp)
            return cleaned;

        var dayKey = IranTime.IranDayKey(DateTime.UtcNow);
        foreach (var code in formDateCodes)
            cleaned.Add(new FormAnswerInput(code, null, dayKey, null, false));
        return cleaned;
    }

    /// <summary>بر اساس ItemCode: موجود → به‌روزرسانی؛ نبود → درج با AddAnswer صریح.</summary>
    private async Task UpsertAnswersAsync(
        FormResponse response,
        IReadOnlyList<FormAnswerInput> answers,
        CancellationToken ct)
    {
        var byCode = response.Answers
            .GroupBy(a => a.ItemCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var a in answers)
        {
            if (string.IsNullOrWhiteSpace(a.ItemCode)) continue;
            var code = a.ItemCode.Trim();
            if (code.Length > 128)
                throw new InvalidOperationException($"کد آیتم بیش از حد طولانی است: {code[..32]}…");

            if (byCode.TryGetValue(code, out var existing))
            {
                existing.ValueCode = a.ValueCode;
                existing.ValueRaw = a.ValueRaw;
                existing.Notes = a.Notes;
                existing.SkippedByRule = a.SkippedByRule;
                existing.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                var created = new FormAnswer
                {
                    ResponseId = response.Id,
                    ItemCode = code,
                    ValueCode = a.ValueCode,
                    ValueRaw = a.ValueRaw,
                    Notes = a.Notes,
                    SkippedByRule = a.SkippedByRule
                };
                await forms.AddAnswerAsync(created, ct);
                if (!response.Answers.Contains(created))
                    response.Answers.Add(created);
                byCode[code] = created;
            }
        }
    }

    /// <summary>از کدهای BASE تولد/تاهل/آدرس سکونت روی موجودیت بیمار می‌نویسد.</summary>
    private static void ApplyDemographicsFromAnswers(Patient patient, IReadOnlyList<FormAnswerInput> answers)
    {
        var birth = answers.FirstOrDefault(a =>
            a.ItemCode.EndsWith("_BASE_birthDate", StringComparison.OrdinalIgnoreCase));
        if (birth is not null)
        {
            var raw = (birth.ValueRaw ?? birth.ValueCode ?? "").Trim();
            if (DateOnly.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var iso))
                patient.Person.BirthDate = iso;
            else if (ShamsiBirthDateParser.TryParse(raw, out var shamsi, out _))
                patient.Person.BirthDate = shamsi;
        }

        var marital = answers.FirstOrDefault(a =>
            a.ItemCode.EndsWith("_BASE_maritalStatus", StringComparison.OrdinalIgnoreCase));
        if (marital is not null)
        {
            var val = (marital.ValueCode ?? marital.ValueRaw ?? "").Trim();
            if (val.Length > 0)
                patient.MaritalStatus = MaritalStatusNormalizer.Normalize(val) ?? val;
        }

        var residence = answers.FirstOrDefault(a =>
            a.ItemCode.EndsWith("_BASE_residence", StringComparison.OrdinalIgnoreCase));
        if (residence is not null &&
            ResidenceAddressParser.TryParse(residence.ValueRaw ?? residence.ValueCode, out var home, out _) &&
            home is not null)
        {
            ResidenceAddressParser.ApplyToPatient(patient, home);
        }
    }

    public async Task<FormResponseDto?> GetResponseForSpecialistAsync(
        Guid patientId, Guid formId, CancellationToken ct = default, bool flagsOnly = false)
    {
        var response = await forms.GetResponseAsync(patientId, formId, ct);
        // نسخهٔ Active ممکن است با FormId پاسخ Submitted یکی نباشد — با Code برگرد
        if (response is null || response.Status != FormResponseStatus.Submitted)
        {
            var formMeta = await forms.GetByIdAsync(formId, includeStructure: false, ct);
            var byCode = formMeta is not null
                ? await forms.GetLatestSubmittedPreadmitAsync(patientId, formMeta.Code, ct)
                : await forms.GetLatestSubmittedPreadmitAsync(patientId, null, ct);
            if (byCode is not null)
                response = byCode;
        }
        // پزشک فقط submitted می‌بیند
        if (response is null) return null;
        if (response.Status != FormResponseStatus.Submitted) return null;
        if (!flagsOnly) return Map(response);

        var structure = await forms.GetByIdAsync(response.FormId, includeStructure: true, ct);
        if (structure is null) return Map(response);
        var flagAnswers = response.Answers
            .Where(a => IsPreadmitSpecialAnswer(structure, a))
            .ToList();
        return new FormResponseDto(
            response.Id, response.PatientId, response.FormId, response.FormCode,
            response.Status.ToString(), response.SubmittedAt,
            flagAnswers.Select(a => new FormAnswerInput(a.ItemCode, a.ValueCode, a.ValueRaw, a.Notes, a.SkippedByRule)).ToList(),
            response.FormVersion);
    }

    /// <summary>هم‌تراز specialCaseAnswers فرانت — برای mode=flags.</summary>
    private static bool IsPreadmitSpecialAnswer(FormDefinition form, FormAnswer a)
    {
        if (a.SkippedByRule) return false;
        var item = form.Items.FirstOrDefault(i =>
            string.Equals(i.Code, a.ItemCode, StringComparison.OrdinalIgnoreCase));
        if (item is null) return false;
        var notes = (a.Notes ?? "").Trim();
        if (notes.Length > 0 &&
            (!string.Equals(item.InputType, "yn_unk", StringComparison.OrdinalIgnoreCase)
             || string.Equals(a.ValueCode, "yes", StringComparison.OrdinalIgnoreCase)))
            return true;
        if (string.Equals(item.InputType, "yn_unk", StringComparison.OrdinalIgnoreCase)
            && string.Equals(a.ValueCode, "yes", StringComparison.OrdinalIgnoreCase))
            return true;
        return PatientService.IsAffirmativeSelectRaw(item.InputType, a.ValueRaw);
    }

    public async Task<FormResponseDto?> GetResponseForOwnerAsync(Guid patientId, Guid formId, Guid actingUserId, CancellationToken ct = default)
    {
        var patient = await patients.GetByIdAsync(patientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");
        if (patient.OwnerUserId != actingUserId)
            throw new UnauthorizedAccessException("فقط مالک پرونده مجاز است.");
        var response = await forms.GetResponseAsync(patientId, formId, ct);
        return response is null ? null : Map(response);
    }

    private async Task<FormStructureDto> MapStructureAsync(FormDefinition form, CancellationToken ct)
    {
        var (isActive, isPreview) = await ChannelFlagsAsync(form, ct);
        return new FormStructureDto(
            form.Id, form.Code, form.Title, form.Status.ToString(), form.Version, form.TargetAudienceJson, form.WarningText,
            form.Sections.OrderBy(s => s.SortOrder).Select(s => new FormSectionDto(s.Id, s.Code, s.Title, s.SortOrder, s.GuideText)).ToList(),
            form.Items.OrderBy(i => i.SortOrder).Select(i => new FormItemDto(
                i.Id, i.SectionId, i.Code, i.LabelFa, i.InputType, i.Required, i.SortOrder,
                i.VisibilityRulesJson, i.HelpText, i.NotesPolicy, i.PrefillFromPatient, i.ReadOnlyIfPrefill,
                i.SelectOptionsJson, i.CodingJson)).ToList(),
            isActive, isPreview);
    }

    private async Task<FormSummaryDto> MapSummaryAsync(FormDefinition form, CancellationToken ct)
    {
        var (isActive, isPreview) = await ChannelFlagsAsync(form, ct);
        return new FormSummaryDto(form.Id, form.Code, form.Title, form.Status.ToString(), form.Version, isActive, isPreview);
    }

    private async Task<(bool IsActive, bool IsPreview)> ChannelFlagsAsync(FormDefinition form, CancellationToken ct)
    {
        var ptr = await channels.GetAsync(form.ClinicId, form.Kind, form.Code, ct);
        return (ptr?.ActiveFormDefinitionId == form.Id, ptr?.PreviewFormDefinitionId == form.Id);
    }

    private static FormResponseDto Map(FormResponse r) => new(
        r.Id, r.PatientId, r.FormId, r.FormCode, r.Status.ToString(), r.SubmittedAt,
        r.Answers.Select(a => new FormAnswerInput(a.ItemCode, a.ValueCode, a.ValueRaw, a.Notes, a.SkippedByRule)).ToList(),
        r.FormVersion);

    private async Task EnsurePointerAsync(
        Guid clinicId, FormKind kind, string code, Guid? previewId, Guid? activeId, CancellationToken ct)
    {
        var ptr = await channels.GetAsync(clinicId, kind, code, ct);
        if (ptr is null)
        {
            ptr = new FormChannelPointer
            {
                ClinicId = clinicId,
                Kind = kind,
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
        var siblings = await forms.ListVersionsByCodeAsync(form.ClinicId, form.Kind, form.Code, false, ct);
        foreach (var s in siblings.Where(x => x.Id != form.Id && x.Status == FormPublishStatus.Published))
        {
            s.Status = FormPublishStatus.Archived;
            s.UpdatedAt = DateTime.UtcNow;
        }

        var ptr = await channels.GetAsync(form.ClinicId, form.Kind, form.Code, ct);
        if (ptr is null)
        {
            await channels.AddAsync(new FormChannelPointer
            {
                ClinicId = form.ClinicId,
                Kind = form.Kind,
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
            Kind = source.Kind,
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

    private static void EnsureDraftMutable(FormDefinition form)
    {
        if (form.Status != FormPublishStatus.Draft)
            throw new InvalidOperationException("نسخهٔ منتشر/آرشیو قفل است؛ ابتدا Fork بزنید.");
    }

    // api/forms فقط پیش‌پذیرش؛ بالینی باید از ClinicalFormService برود
    private static void EnsurePreAdmit(FormDefinition form)
    {
        if (form.Kind != FormKind.PreAdmit)
            throw new InvalidOperationException("این اندپوینت فقط فرم پیش‌پذیرش را می‌پذیرد.");
    }
}
