/*
 File: backend/src/Nabz.Infrastructure/Services/HisReceptionResultService.cs
 Description: UC-ADM-39 — sync/list نتایج HisReception؛ بدون ویو → خالی امن
 Parent Dependencies: IHisReceptionResultRepository, IHisInsuranceSource, IPatientRepository, IHisReceptionRepository
 */

using Nabz.Application.Abstractions;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Domain.Entities;

namespace Nabz.Infrastructure.Services;

public sealed class HisReceptionResultService(
    IHisReceptionResultRepository results,
    IHisReceptionRepository receptions,
    IPatientRepository patients,
    IHisInsuranceSource source,
    IUnitOfWork uow) : IHisReceptionResultService
{
    public async Task<IReadOnlyList<HisReceptionResultDto>> ListByReceptionAsync(
        Guid clinicId, string externalReceptionId, CancellationToken ct = default)
    {
        var rid = (externalReceptionId ?? "").Trim();
        if (rid.Length == 0) return [];
        var rows = await results.ListByClinicReceptionAsync(clinicId, rid, ct);
        return rows.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<HisReceptionResultDto>> ListByPatientReceptionsAsync(
        Guid patientId, CancellationToken ct = default)
    {
        var patient = await patients.GetByIdAsync(patientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");
        var his = await receptions.ListByClinicPersonAsync(
            patient.ClinicId, patient.PersonId, null, null, includeCancelled: false, ct);
        var ids = his.Select(x => x.ExternalReceptionId).Distinct(StringComparer.Ordinal).ToList();
        if (ids.Count == 0) return [];
        var rows = await results.ListByClinicReceptionIdsAsync(patient.ClinicId, ids, ct);
        return rows.Select(Map).ToList();
    }

    public async Task<HisReceptionResultSyncResult> SyncForReceptionAsync(
        Guid clinicId, string externalReceptionId, CancellationToken ct = default)
    {
        var rid = (externalReceptionId ?? "").Trim();
        if (rid.Length == 0)
            throw new InvalidOperationException("شناسهٔ مراجعه الزامی است.");

        var (remote, warning) = await source.FetchReceptionResultsAsync(clinicId, rid, ct);
        var now = DateTime.UtcNow;
        var upserted = 0;

        foreach (var row in remote)
        {
            var lineId = (row.ExternalLineId ?? "").Trim();
            if (lineId.Length == 0) continue;
            var title = (row.Title ?? "").Trim();
            if (title.Length == 0) title = lineId;

            var existing = await results.GetByClinicReceptionLineAsync(clinicId, rid, lineId, ct);
            if (existing is null)
            {
                await results.AddAsync(new HisReceptionResult
                {
                    ClinicId = clinicId,
                    ExternalReceptionId = rid,
                    ExternalLineId = lineId,
                    ServiceExternalId = NullIfEmpty(row.ServiceExternalId),
                    Title = title,
                    DomainRaw = NullIfEmpty(row.DomainRaw),
                    StatusRaw = NullIfEmpty(row.StatusRaw),
                    ValueRaw = NullIfEmpty(row.ValueRaw),
                    LastSyncedAt = now
                }, ct);
            }
            else
            {
                existing.ServiceExternalId = NullIfEmpty(row.ServiceExternalId);
                existing.Title = title;
                existing.DomainRaw = NullIfEmpty(row.DomainRaw);
                existing.StatusRaw = NullIfEmpty(row.StatusRaw);
                existing.ValueRaw = NullIfEmpty(row.ValueRaw);
                existing.LastSyncedAt = now;
                existing.UpdatedAt = now;
            }
            upserted++;
        }

        await uow.SaveChangesAsync(ct);
        return new HisReceptionResultSyncResult(upserted, warning);
    }

    private static string? NullIfEmpty(string? s)
        => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static HisReceptionResultDto Map(HisReceptionResult x) =>
        new(x.Id, x.ExternalReceptionId, x.ExternalLineId, x.ServiceExternalId,
            x.Title, x.DomainRaw, x.StatusRaw, x.ValueRaw, x.LastSyncedAt);
}
