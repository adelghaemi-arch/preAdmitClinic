/*
 File: backend/src/Nabz.Infrastructure/Services/ReportTemplateService.cs
 Description: ایجاد/ویرایش/انتشار قالب گزارش EMR + ممیزی (UC-ADM-28/29)
 Parent Dependencies: IReportTemplateRepository, IPlatformRepository, ReportTemplateDefinitionValidator
 */

using Nabz.Application.Abstractions;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Application.Reports;
using Nabz.Domain.Entities;
using Nabz.Domain.Enums;

namespace Nabz.Infrastructure.Services;

public sealed class ReportTemplateService(
    IReportTemplateRepository templates,
    IPlatformRepository platform,
    IUnitOfWork uow) : IReportTemplateService
{
    public async Task<IReadOnlyList<ReportTemplateSummaryDto>> ListAsync(Guid clinicId, bool publishedOnly, CancellationToken ct = default)
    {
        var rows = await templates.ListByClinicAsync(clinicId, publishedOnly, ct);
        return rows.Select(MapSummary).ToList();
    }

    public async Task<ReportTemplateDetailDto?> GetAsync(Guid clinicId, Guid id, CancellationToken ct = default)
    {
        var entity = await templates.GetByIdAsync(id, ct);
        if (entity is null || entity.ClinicId != clinicId) return null;
        return MapDetail(entity);
    }

    public async Task<ReportTemplateDetailDto> UpsertAsync(Guid clinicId, UpsertReportTemplateRequest request, string actor, CancellationToken ct = default)
    {
        var code = (request.Code ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(code) || code.Length > 64)
            throw new InvalidOperationException("کد قالب نامعتبر است.");
        var title = (request.Title ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
            throw new InvalidOperationException("عنوان قالب الزامی است.");

        // اعتبارسنجی اسکیما قبل از ذخیره — منبع غیرمجاز رد می‌شود
        var doc = ReportTemplateDefinitionValidator.ParseAndValidate(request.DefinitionJson);
        var definitionJson = ReportTemplateDefinitionValidator.Serialize(doc);

        ReportTemplate entity;
        if (request.Id is Guid id)
        {
            entity = await templates.GetByIdAsync(id, ct)
                ?? throw new InvalidOperationException("قالب یافت نشد.");
            if (entity.ClinicId != clinicId)
                throw new InvalidOperationException("قالب متعلق به این کلینیک نیست.");
            // پس از انتشار، ویرایش فقط با نسخهٔ جدید Draft مجاز است
            if (entity.Status == ReportTemplateStatus.Published)
                throw new InvalidOperationException("قالب منتشرشده را نمی‌توان مستقیم ویرایش کرد؛ نسخهٔ Draft جدید بسازید.");
        }
        else
        {
            var version = request.Version is > 0 ? request.Version.Value : 1;
            var clash = await templates.GetByClinicAndCodeAsync(clinicId, code, version, ct);
            if (clash is not null)
                throw new InvalidOperationException("کد/نسخهٔ قالب تکراری است.");
            entity = new ReportTemplate
            {
                ClinicId = clinicId,
                Code = code,
                Version = version,
                Status = ReportTemplateStatus.Draft
            };
            await templates.AddAsync(entity, ct);
        }

        entity.Code = code;
        entity.Title = title;
        entity.DefinitionJson = definitionJson;
        entity.CreatedByActor = string.IsNullOrWhiteSpace(actor) ? "unknown" : actor.Trim();
        entity.UpdatedAt = DateTime.UtcNow;

        await platform.AddAuditAsync(new PlatformAuditEntry
        {
            Actor = entity.CreatedByActor,
            Action = "REPORT_TEMPLATE_UPSERT",
            Target = entity.Id.ToString(),
            Detail = $"{entity.Code}@v{entity.Version}"
        }, ct);
        await uow.SaveChangesAsync(ct);
        return MapDetail(entity);
    }

    public async Task<ReportTemplateDetailDto> PublishAsync(Guid clinicId, Guid id, string actor, CancellationToken ct = default)
    {
        var entity = await templates.GetByIdAsync(id, ct)
            ?? throw new InvalidOperationException("قالب یافت نشد.");
        if (entity.ClinicId != clinicId)
            throw new InvalidOperationException("قالب متعلق به این کلینیک نیست.");
        // انتشار دوباره بدون تغییر مجاز است (idempotent)
        _ = ReportTemplateDefinitionValidator.ParseAndValidate(entity.DefinitionJson);
        entity.Status = ReportTemplateStatus.Published;
        entity.UpdatedAt = DateTime.UtcNow;
        entity.CreatedByActor = string.IsNullOrWhiteSpace(actor) ? entity.CreatedByActor : actor.Trim();

        await platform.AddAuditAsync(new PlatformAuditEntry
        {
            Actor = entity.CreatedByActor,
            Action = "REPORT_TEMPLATE_PUBLISH",
            Target = entity.Id.ToString(),
            Detail = $"{entity.Code}@v{entity.Version}"
        }, ct);
        await uow.SaveChangesAsync(ct);
        return MapDetail(entity);
    }

    private static ReportTemplateSummaryDto MapSummary(ReportTemplate t) => new(
        t.Id, t.ClinicId, t.Code, t.Title, t.Version, t.Status, t.CreatedByActor, t.UpdatedAt);

    private static ReportTemplateDetailDto MapDetail(ReportTemplate t) => new(
        t.Id, t.ClinicId, t.Code, t.Title, t.Version, t.Status, t.DefinitionJson,
        t.CreatedByActor, t.CreatedAt, t.UpdatedAt);
}
