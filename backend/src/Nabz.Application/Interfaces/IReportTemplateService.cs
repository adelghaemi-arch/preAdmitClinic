/*
 File: backend/src/Nabz.Application/Interfaces/IReportTemplateService.cs
 Description: CRUD/انتشار قالب گزارش EMR (UC-ADM-28/29)
 Parent Dependencies: ReportTemplateDefinition
 */

using Nabz.Domain.Enums;

namespace Nabz.Application.Interfaces;

public record ReportTemplateSummaryDto(
    Guid Id,
    Guid ClinicId,
    string Code,
    string Title,
    int Version,
    ReportTemplateStatus Status,
    string CreatedByActor,
    DateTime UpdatedAt);

public record ReportTemplateDetailDto(
    Guid Id,
    Guid ClinicId,
    string Code,
    string Title,
    int Version,
    ReportTemplateStatus Status,
    string DefinitionJson,
    string CreatedByActor,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record UpsertReportTemplateRequest(
    Guid? Id,
    string Code,
    string Title,
    string DefinitionJson,
    int? Version = null);

public interface IReportTemplateService
{
    Task<IReadOnlyList<ReportTemplateSummaryDto>> ListAsync(Guid clinicId, bool publishedOnly, CancellationToken ct = default);
    Task<ReportTemplateDetailDto?> GetAsync(Guid clinicId, Guid id, CancellationToken ct = default);
    Task<ReportTemplateDetailDto> UpsertAsync(Guid clinicId, UpsertReportTemplateRequest request, string actor, CancellationToken ct = default);
    Task<ReportTemplateDetailDto> PublishAsync(Guid clinicId, Guid id, string actor, CancellationToken ct = default);
}
