/*
 File: backend/src/Nabz.Infrastructure/Services/ReportExecutionService.cs
 Description: اجرای قطعی گزارش EMR با ACL منبع و ممیزی (UC-SPC-14)
 Parent Dependencies: IReportTemplateRepository, IPatientRepository, IFormRepository, IClinicalFormRepository, IEvidenceRepository
 */

using System.Text.Json;
using Nabz.Application.Abstractions;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Application.Reports;
using Nabz.Domain.Entities;
using Nabz.Domain.Enums;
using Nabz.Infrastructure.Reports;

namespace Nabz.Infrastructure.Services;

public sealed class ReportExecutionService(
    IReportTemplateRepository templates,
    IPatientRepository patients,
    IFormRepository forms,
    IClinicalFormRepository clinicalForms,
    IEvidenceRepository evidence,
    IPlatformRepository platform,
    IUnitOfWork uow) : IReportExecutionService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task<ReportRenderModelDto> ExecuteAsync(
        Guid clinicId,
        ExecuteReportRequest request,
        string actor,
        IReadOnlyList<string> roles,
        CancellationToken ct = default)
    {
        var roleSet = new HashSet<string>(roles ?? [], StringComparer.OrdinalIgnoreCase);
        var isSpecialist = roleSet.Contains(nameof(AppRole.Specialist));
        var isAdminOrPlatform = roleSet.Contains(nameof(AppRole.Admin)) || roleSet.Contains(nameof(AppRole.Platform));
        if (!isSpecialist && !isAdminOrPlatform)
            throw new UnauthorizedAccessException("اجرای گزارش برای این نقش مجاز نیست.");

        var template = await templates.GetByIdAsync(request.TemplateId, ct)
            ?? throw new InvalidOperationException("قالب یافت نشد.");
        if (template.ClinicId != clinicId)
            throw new InvalidOperationException("قالب متعلق به این کلینیک نیست.");
        // پزشک فقط Published؛ ادمین می‌تواند Draft را برای پیش‌نمایش اجرا کند
        if (template.Status != ReportTemplateStatus.Published && !isAdminOrPlatform)
            throw new InvalidOperationException("قالب هنوز منتشر نشده است.");

        if (request.PatientId == Guid.Empty)
            throw new InvalidOperationException("patientId الزامی است.");

        var patient = await patients.GetByIdAsync(request.PatientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");
        if (patient.ClinicId != clinicId)
            throw new InvalidOperationException("بیمار متعلق به این کلینیک نیست.");

        var definition = ReportTemplateDefinitionValidator.ParseAndValidate(template.DefinitionJson);
        ValidateRuntimeParameters(definition, request);

        var data = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        var skipped = new List<string>();

        foreach (var ds in definition.DataSources)
        {
            if (!CanAccessSource(ds.SourceId, isSpecialist, isAdminOrPlatform))
            {
                skipped.Add(ds.SourceId);
                continue;
            }

            var payload = await LoadSourceAsync(ds.SourceId, patient, clinicId, request, ct);
            data[ds.Key] = JsonSerializer.SerializeToElement(payload, JsonOpts);
        }

        var blocks = DeterministicReportBinder.Bind(definition, data);

        await platform.AddAuditAsync(new PlatformAuditEntry
        {
            Actor = string.IsNullOrWhiteSpace(actor) ? "unknown" : actor.Trim(),
            Action = "REPORT_EXECUTE",
            Target = template.Id.ToString(),
            Detail = $"patient={patient.Id};skipped={string.Join(',', skipped)}"
        }, ct);
        await uow.SaveChangesAsync(ct);

        return new ReportRenderModelDto(
            template.Id,
            template.Code,
            template.Title,
            patient.Id,
            blocks,
            data,
            skipped,
            DateTime.UtcNow);
    }

    private static bool CanAccessSource(string sourceId, bool isSpecialist, bool isAdminOrPlatform)
        => sourceId switch
        {
            // پاسخ فرم کامل فقط پزشک — هم‌تراز GET /api/forms/responses و clinical chart
            ApprovedReportDataSourceIds.PatientFormResponses => isSpecialist,
            ApprovedReportDataSourceIds.PatientDocumentsMeta => isSpecialist,
            ApprovedReportDataSourceIds.PatientClinicalFormResponses => isSpecialist,
            ApprovedReportDataSourceIds.PatientOpenVisitMeta => isSpecialist,
            ApprovedReportDataSourceIds.PatientProfile => isSpecialist || isAdminOrPlatform,
            ApprovedReportDataSourceIds.PatientIntakeFlags => isSpecialist || isAdminOrPlatform,
            _ => false
        };

    private static void ValidateRuntimeParameters(ReportTemplateDefinitionDoc definition, ExecuteReportRequest request)
    {
        var bag = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["patientId"] = request.PatientId.ToString()
        };
        if (request.Parameters is not null)
        {
            foreach (var kv in request.Parameters)
                bag[kv.Key] = kv.Value;
        }

        foreach (var p in definition.Parameters.Where(x => x.Required))
        {
            if (!bag.TryGetValue(p.Name, out var v) || string.IsNullOrWhiteSpace(v))
                throw new InvalidOperationException($"پارامتر الزامی ناقص: {p.Name}");
        }
    }

    private async Task<object> LoadSourceAsync(
        string sourceId,
        Patient patient,
        Guid clinicId,
        ExecuteReportRequest request,
        CancellationToken ct)
    {
        return sourceId switch
        {
            ApprovedReportDataSourceIds.PatientProfile => MapProfile(patient),
            ApprovedReportDataSourceIds.PatientIntakeFlags => new
            {
                intakeCompleted = patient.IntakeCompleted,
                assignedPathwayTitle = patient.AssignedPathwayTitle,
                description = patient.Description
            },
            ApprovedReportDataSourceIds.PatientDocumentsMeta => await LoadDocumentsMetaAsync(patient.Id, ct),
            ApprovedReportDataSourceIds.PatientFormResponses => await LoadFormResponsesAsync(patient.Id, clinicId, request, ct),
            ApprovedReportDataSourceIds.PatientClinicalFormResponses =>
                await LoadClinicalFormResponsesAsync(patient.Id, clinicId, request, ct),
            ApprovedReportDataSourceIds.PatientOpenVisitMeta =>
                await LoadOpenVisitMetaAsync(patient.Id, clinicId, ct),
            _ => new { }
        };
    }

    private static object MapProfile(Patient patient)
    {
        var person = patient.Person;
        var fullName = person is null
            ? string.Empty
            : $"{person.FirstName} {person.LastName}".Trim();
        int? age = null;
        if (person?.BirthDate is DateOnly bd)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            age = today.Year - bd.Year - (today < bd.AddYears(today.Year - bd.Year) ? 1 : 0);
        }

        return new
        {
            id = patient.Id,
            fullName,
            firstName = person?.FirstName,
            lastName = person?.LastName,
            // کدملی/موبایل در snapshot هست؛ بلوک stub هرگز به LLM فرستاده نمی‌شود
            nationalId = person?.NationalId,
            phone = person?.Mobile,
            gender = person?.Gender,
            maritalStatus = patient.MaritalStatus,
            age,
            intakeCompleted = patient.IntakeCompleted,
            assignedPathwayTitle = patient.AssignedPathwayTitle
        };
    }

    private async Task<object> LoadDocumentsMetaAsync(Guid patientId, CancellationToken ct)
    {
        var groups = await evidence.ListDocumentGroupsByPatientAsync(patientId, ct);
        var nodes = groups.Select(g => new
        {
            id = g.Id.ToString(),
            label = string.IsNullOrWhiteSpace(g.TypeLabelFa) ? g.DocumentType : g.TypeLabelFa
        }).ToList();
        var edges = new List<object>();
        for (var i = 0; i + 1 < nodes.Count; i++)
            edges.Add(new { from = nodes[i].id, to = nodes[i + 1].id, label = "بعدی" });

        var chart = groups.Select(g => new
        {
            label = string.IsNullOrWhiteSpace(g.TypeLabelFa) ? g.DocumentType : g.TypeLabelFa,
            value = (double)(g.Files?.Count ?? 0)
        }).ToList();

        return new
        {
            groups = groups.Select(g => new
            {
                id = g.Id,
                type = g.DocumentType,
                label = g.TypeLabelFa,
                fileCount = g.Files?.Count ?? 0
            }).ToList(),
            nodes,
            edges,
            chart
        };
    }

    private async Task<object> LoadFormResponsesAsync(
        Guid patientId,
        Guid clinicId,
        ExecuteReportRequest request,
        CancellationToken ct)
    {
        var formCode = request.Parameters is not null && request.Parameters.TryGetValue("formCode", out var fc)
            ? fc
            : null;
        var catalog = await forms.ListByClinicWithStructureAsync(clinicId, FormKind.PreAdmit, ct);
        var published = catalog.Where(f => f.Status == FormPublishStatus.Published).ToList();
        if (!string.IsNullOrWhiteSpace(formCode))
            published = published.Where(f => string.Equals(f.Code, formCode, StringComparison.OrdinalIgnoreCase)).ToList();

        var formRows = new List<(string FormCode, string FormTitle, string Status, DateTime? SubmittedAt)>();
        var answersFlat = new List<object>();
        foreach (var form in published)
        {
            var response = await forms.GetResponseAsync(patientId, form.Id, ct);
            if (response is null || response.Status != FormResponseStatus.Submitted)
                continue;

            formRows.Add((form.Code, form.Title, response.Status.ToString(), response.SubmittedAt));

            foreach (var ans in response.Answers ?? [])
            {
                var item = form.Items.FirstOrDefault(i =>
                    string.Equals(i.Code, ans.ItemCode, StringComparison.OrdinalIgnoreCase));
                answersFlat.Add(new
                {
                    formCode = form.Code,
                    itemCode = ans.ItemCode,
                    label = item?.LabelFa ?? "",
                    value = ans.ValueRaw ?? ans.ValueCode ?? ""
                });
            }
        }

        return new
        {
            forms = formRows.Select(r => new
            {
                formCode = r.FormCode,
                formTitle = r.FormTitle,
                status = r.Status,
                submittedAt = r.SubmittedAt
            }).ToList(),
            answers = answersFlat,
            chart = formRows.Select(r => new { label = r.FormCode, value = 1d }).ToList()
        };
    }

    /// <summary>
    /// پاسخ‌های بالینی یک visit؛ visitId اختیاری از Parameters؛ پیش‌فرض visit باز؛ بدون visit → خالی.
    /// </summary>
    private async Task<object> LoadClinicalFormResponsesAsync(
        Guid patientId,
        Guid clinicId,
        ExecuteReportRequest request,
        CancellationToken ct)
    {
        ClinicalVisit? visit = null;
        if (request.Parameters is not null
            && request.Parameters.TryGetValue("visitId", out var visitRaw)
            && Guid.TryParse(visitRaw, out var visitId)
            && visitId != Guid.Empty)
        {
            visit = await clinicalForms.GetVisitAsync(visitId, ct);
            // visit باید متعلق به همان بیمار/کلینیک درخواست باشد
            if (visit is not null && (visit.PatientId != patientId || visit.ClinicId != clinicId))
                throw new InvalidOperationException("visitId با بیمار/کلینیک هم‌خوان نیست.");
        }
        else
        {
            visit = await clinicalForms.GetOpenVisitAsync(clinicId, patientId, ct);
        }

        if (visit is null)
        {
            return new
            {
                visitId = (Guid?)null,
                forms = Array.Empty<object>(),
                answers = Array.Empty<object>(),
                chart = Array.Empty<object>()
            };
        }

        var responses = await clinicalForms.ListVisitResponsesAsync(visit.Id, ct);
        var formRows = new List<object>();
        var answersFlat = new List<object>();
        foreach (var response in responses)
        {
            var form = response.Form;
            formRows.Add(new
            {
                formCode = response.FormCode,
                formTitle = form?.Title ?? response.FormCode,
                status = response.Status.ToString(),
                authorUserId = response.AuthorUserId,
                submittedAt = response.SubmittedAt
            });

            foreach (var ans in response.Answers ?? [])
            {
                if (ans.SkippedByRule) continue;
                var item = form?.Items?.FirstOrDefault(i =>
                    string.Equals(i.Code, ans.ItemCode, StringComparison.OrdinalIgnoreCase));
                answersFlat.Add(new
                {
                    formCode = response.FormCode,
                    itemCode = ans.ItemCode,
                    label = item?.LabelFa ?? "",
                    value = ans.ValueRaw ?? ans.ValueCode ?? "",
                    authorUserId = response.AuthorUserId
                });
            }
        }

        return new
        {
            visitId = visit.Id,
            closedAt = visit.ClosedAt,
            forms = formRows,
            answers = answersFlat,
            chart = responses.Select(r => new { label = r.FormCode, value = 1d }).ToList()
        };
    }

    private async Task<object> LoadOpenVisitMetaAsync(Guid patientId, Guid clinicId, CancellationToken ct)
    {
        var visit = await clinicalForms.GetOpenVisitAsync(clinicId, patientId, ct);
        if (visit is null)
            return new { open = false, visitId = (Guid?)null, responseCount = 0 };

        var responses = await clinicalForms.ListVisitResponsesAsync(visit.Id, ct);
        return new
        {
            open = true,
            visitId = visit.Id,
            openedAt = visit.OpenedAt,
            openedByUserId = visit.OpenedByUserId,
            responseCount = responses.Count
        };
    }
}
