/*
 File: backend/src/Nabz.Application/Interfaces/IClinicalFormService.cs
 Description: قرارداد فرم بالینی — تعریف، visit، صف، draft/submit، peer، hydrate، override مخاطب، تگ تخصص
 Parent Dependencies: FormKind, FormOwnerScope, FormResponseStatus
 */

using Nabz.Domain.Enums;

namespace Nabz.Application.Interfaces;

public record ClinicalFormSummaryDto(
    Guid Id, string Code, string Title, string Status, int Version,
    string OwnerScope, Guid? OwnerUserId, int SortOrder, string TargetAudienceJson,
    string? SpecialtyTagsJson = null);

public record ClinicalFormStructureDto(
    Guid Id, string Code, string Title, string Status, int Version,
    string OwnerScope, Guid? OwnerUserId, string TargetAudienceJson, string? WarningText,
    IReadOnlyList<FormSectionDto> Sections, IReadOnlyList<FormItemDto> Items,
    string? SpecialtyTagsJson = null);

public record ClinicalVisitDto(Guid Id, Guid ClinicId, Guid PatientId, Guid OpenedByUserId, DateTime OpenedAt, DateTime? ClosedAt);

public record ClinicalQueueItemDto(
    Guid FormId, string Code, string Title, string OwnerScope, Guid? OwnerUserId,
    int PriorityRank, bool AudienceMatch, string? AudienceRejectReason,
    string? MyResponseStatus, Guid? MyResponseId,
    bool SpecialtyMatch = false);

public record ClinicalResponseDto(
    Guid Id, Guid PatientId, Guid FormId, string FormCode, Guid AuthorUserId, Guid VisitId,
    string Status, DateTime? SubmittedAt, IReadOnlyList<FormAnswerInput> Answers,
    bool IncludeAudienceHidden = false);

public record ClinicalPeerResponseDto(
    Guid ResponseId, Guid FormId, string FormCode, string FormTitle, Guid AuthorUserId,
    string Status, DateTime? SubmittedAt, IReadOnlyList<ClinicalPeerSectionDto> Sections);

public record ClinicalPeerSectionDto(string SectionCode, string SectionTitle, IReadOnlyList<FormAnswerInput> FilledAnswers);

public record ClinicalHydrateDto(
    ClinicalFormStructureDto Form,
    ClinicalVisitDto Visit,
    ClinicalResponseDto? MyResponse,
    IReadOnlyList<string> VisibleItemCodes,
    IReadOnlyList<FormAnswerInput> PrefillAnswers,
    string? AudienceRejectReason,
    bool IncludeAudienceHidden = false);

public interface IClinicalFormService
{
    Task<ClinicalFormSummaryDto> UpsertDefinitionAsync(
        Guid clinicId, Guid actingUserId, bool asClinicAdmin,
        Guid? formId, string code, string title, string? warningText, string targetAudienceJson,
        int? sortOrder, string? specialtyTagsJson = null, CancellationToken ct = default);

    Task UpsertStructureAsync(Guid formId, Guid actingUserId, bool asClinicAdmin,
        IReadOnlyList<FormSectionUpsert> sections, IReadOnlyList<FormItemUpsert> items, CancellationToken ct = default);

    Task PublishAsync(Guid formId, Guid actingUserId, bool asClinicAdmin, CancellationToken ct = default);

    Task<IReadOnlyList<ClinicalFormSummaryDto>> ListDefinitionsAsync(
        Guid clinicId, Guid actingUserId, bool asClinicAdmin, CancellationToken ct = default);

    Task<ClinicalFormStructureDto?> GetStructureAsync(Guid formId, CancellationToken ct = default);

    Task<ClinicalVisitDto> EnsureOpenVisitAsync(Guid clinicId, Guid patientId, Guid actingUserId, CancellationToken ct = default);

    Task<ClinicalVisitDto?> GetCurrentVisitAsync(Guid clinicId, Guid patientId, CancellationToken ct = default);

    /// <summary>بستن visit باز؛ ویزیت جدید فقط با EnsureOpen دستی ساخته می‌شود.</summary>
    Task<ClinicalVisitDto> CloseVisitAsync(Guid visitId, Guid actingUserId, CancellationToken ct = default);

    Task<IReadOnlyList<ClinicalQueueItemDto>> GetFormQueueAsync(
        Guid clinicId, Guid patientId, Guid actingUserId, Guid visitId, CancellationToken ct = default);

    Task<ClinicalResponseDto> SaveResponseAsync(
        Guid patientId, Guid formId, Guid visitId, Guid actingUserId,
        FormResponseStatus status, IReadOnlyList<FormAnswerInput> answers,
        bool? includeAudienceHidden = null, CancellationToken ct = default);

    Task<ClinicalResponseDto?> GetMyResponseAsync(
        Guid patientId, Guid formId, Guid visitId, Guid actingUserId, CancellationToken ct = default);

    Task<IReadOnlyList<ClinicalPeerResponseDto>> ListPeerResponsesAsync(
        Guid patientId, Guid actingUserId, Guid? visitId, CancellationToken ct = default);

    Task<ClinicalHydrateDto> HydrateAsync(
        Guid formId, Guid patientId, Guid visitId, Guid actingUserId, CancellationToken ct = default);

    /// <summary>ورود بستهٔ قالب‌های بالینی کلینیک (Kind=Clinical، OwnerScope=Clinic) — seed/استارت.</summary>
    Task<FormPackageImportResult> ImportPackageAsync(Guid clinicId, FormPackageDto package, CancellationToken ct = default);
}
