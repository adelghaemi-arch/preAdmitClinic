/*
 File: backend/src/Nabz.Application/Interfaces/IPacsStudyService.cs
 Description: UC-ADM-44 — فهرست فقط‌خواندنی مطالعات تصویر (اسکلت PACS)
 Parent Dependencies: —
 */

namespace Nabz.Application.Interfaces;

public record PacsStudyDto(
    Guid Id,
    Guid ClinicId,
    Guid? PatientId,
    string ExternalStudyId,
    string Modality,
    string TitleFa,
    DateOnly? StudyDate,
    string Status,
    string SourceSystem,
    DateTime? LastSyncedAt);

public interface IPacsStudyService
{
    Task<IReadOnlyList<PacsStudyDto>> ListByPatientAsync(Guid patientId, CancellationToken ct = default);
    Task<IReadOnlyList<PacsStudyDto>> ListByClinicAsync(Guid clinicId, int take = 100, CancellationToken ct = default);
}
