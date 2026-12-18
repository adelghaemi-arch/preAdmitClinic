/*
 File: backend/src/Nabz.Infrastructure/Services/PacsStudyService.cs
 Description: UC-ADM-44 — مطالعات PACS؛ بدون فید → خالی امن
 Parent Dependencies: IPacsStudyRepository
 */

using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;

namespace Nabz.Infrastructure.Services;

public sealed class PacsStudyService(IPacsStudyRepository studies) : IPacsStudyService
{
    public async Task<IReadOnlyList<PacsStudyDto>> ListByPatientAsync(
        Guid patientId, CancellationToken ct = default)
    {
        var rows = await studies.ListByPatientAsync(patientId, ct);
        return rows.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<PacsStudyDto>> ListByClinicAsync(
        Guid clinicId, int take = 100, CancellationToken ct = default)
    {
        var rows = await studies.ListByClinicAsync(clinicId, Math.Clamp(take, 1, 500), ct);
        return rows.Select(Map).ToList();
    }

    private static PacsStudyDto Map(Domain.Entities.PacsStudy x) =>
        new(x.Id, x.ClinicId, x.PatientId, x.ExternalStudyId, x.Modality, x.TitleFa,
            x.StudyDate, x.Status, x.SourceSystem, x.LastSyncedAt);
}
