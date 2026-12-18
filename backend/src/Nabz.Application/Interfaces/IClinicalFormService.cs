/*
 File: backend/src/Nabz.Application/Interfaces/IClinicalFormService.cs
 Description: فرم بالینی — کانال Active/Preview، نسخه‌بندی، visit، صف، package schemaVersion 3
 Parent Dependencies: FormKind, FormOwnerScope, FormResponseStatus, FormChannel
 */

using Nabz.Domain.Enums;

namespace Nabz.Application.Interfaces;

public record ClinicalFormSummaryDto(
    Guid Id, string Code, string Title, string Status, int Version,
    string OwnerScope, Guid? OwnerUserId, int SortOrder, string TargetAudienceJson,
    string? SpecialtyTagsJson = null,
    bool IsActive = false, bool IsPreview = false);

public record ClinicalFormStructureDto(
    Guid Id, string Code, string Title, string Status, int Version,
    string OwnerScope, Guid? OwnerUserId, string TargetAudienceJson, string? WarningText,
    IReadOnlyList<FormSectionDto> Sections, IReadOnlyList<FormItemDto> Items,
    string? SpecialtyTagsJson = null,
    bool IsActive = false, bool IsPreview = false);

public record ClinicalVisitDto(
    Guid Id, Guid ClinicId, Guid PatientId, Guid OpenedByUserId, DateTime OpenedAt, DateTime? ClosedAt,
    string? ExternalHisReceptionId = null, string? HisInsuranceExternalId = null);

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

    Task PublishAsync(Guid formId, Guid actingUserId, bool asClinicAdmin, bool setActive = true, CancellationToken ct = default);

    Task<ClinicalFormSummaryDto> ForkFormAsync(Guid formId, Guid actingUserId, bool asClinicAdmin, CancellationToken ct = default);

    Task SetChannelAsync(Guid clinicId, string code, Guid? activeFormId, Guid? previewFormId, CancellationToken ct = default);

    Task<FormChannelDto?> GetChannelAsync(Guid clinicId, string code, CancellationToken ct = default);

    Task<IReadOnlyList<ClinicalFormSummaryDto>> ListVersionsAsync(Guid clinicId, string code, CancellationToken ct = default);

    Task ApplyStructureFromPackageFormAsync(
        Guid formId, Guid actingUserId, bool asClinicAdmin, FormPackageFormDto packageForm, CancellationToken ct = default);

    Task<IReadOnlyList<ClinicalFormSummaryDto>> ListDefinitionsAsync(
        Guid clinicId, Guid actingUserId, bool asClinicAdmin, CancellationToken ct = default);

    Task<ClinicalFormStructureDto?> GetStructureAsync(Guid formId, CancellationToken ct = default);

    Task<ClinicalVisitDto> EnsureOpenVisitAsync(Guid clinicId, Guid patientId, Guid actingUserId, CancellationToken ct = default);

    Task<ClinicalVisitDto?> GetCurrentVisitAsync(Guid clinicId, Guid patientId, CancellationToken ct = default);

    /// <summary>بستن visit باز؛ ویزیت جدید فقط با EnsureOpen دستی ساخته می‌شود.</summary>
    Task<ClinicalVisitDto> CloseVisitAsync(Guid visitId, Guid actingUserId, CancellationToken ct = default);

    /// <summary>UC-SPC-23 — اتصال/قطع HisReception به جلسهٔ باز (اختیاری).</summary>
    Task<ClinicalVisitDto> AttachHisReceptionAsync(
        Guid visitId, string? externalHisReceptionId, string? hisInsuranceExternalId, CancellationToken ct = default);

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

    Task<FormPackageDto> ExportPackageAsync(Guid clinicId, CancellationToken ct = default);

    /// <summary>ورود بستهٔ قالب‌های بالینی — insert-only؛ کانال Active برای Published.</summary>
    Task<FormPackageImportResult> ImportPackageAsync(Guid clinicId, FormPackageDto package, CancellationToken ct = default);
}
