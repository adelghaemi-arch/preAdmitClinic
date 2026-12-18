/*
 File: backend/src/Nabz.Application/Interfaces/ICompanionLinkService.cs
 Description: UC-CMP-02/07 · UC-OWN-17 — لینک همراه و دسترسی manage/follow
 Parent Dependencies: —
 */

namespace Nabz.Application.Interfaces;

public record CompanionVisibilityDto(
    bool Journey,
    bool Results,
    bool Diagnoses,
    bool Medications,
    bool Allergies,
    bool FamilyHistory,
    bool Reports,
    bool ClinicalIntake);

public record CompanionLinkDto(
    Guid Id,
    Guid CompanionUserId,
    Guid PatientId,
    string Relationship,
    string Permission,
    CompanionVisibilityDto Visibility,
    string? PatientFullName = null,
    string? PatientNationalId = null,
    bool PatientIntakeCompleted = false);

public record LinkCompanionRequest(
    string QrToken,
    string NationalId,
    string Relationship,
    string Permission);

public interface ICompanionLinkService
{
    Task<IReadOnlyList<CompanionLinkDto>> ListMineAsync(Guid companionUserId, CancellationToken ct = default);

    Task<CompanionLinkDto> LinkAsync(
        Guid companionUserId, LinkCompanionRequest request, CancellationToken ct = default);

    Task UnlinkAsync(Guid companionUserId, Guid patientId, CancellationToken ct = default);

    /// <summary>آیا کاربر برای این بیمار manage دارد (مالک پرونده یا لینک manage).</summary>
    Task<bool> CanManagePatientAsync(Guid userId, Guid patientId, CancellationToken ct = default);

    Task<bool> CanAccessPatientAsync(Guid userId, Guid patientId, CancellationToken ct = default);
}
