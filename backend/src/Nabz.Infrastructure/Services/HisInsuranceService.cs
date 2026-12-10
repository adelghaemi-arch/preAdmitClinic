/*
 File: backend/src/Nabz.Infrastructure/Services/HisInsuranceService.cs
 Description: همگام کاتالوگ بیمه HIS با ExternalId و وضعیت فعال (UC-ADM-32)
 Parent Dependencies: IHisInsuranceRepository, IHisInsuranceSource, IUnitOfWork
 */

using Nabz.Application.Abstractions;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Domain.Entities;

namespace Nabz.Infrastructure.Services;

public sealed class HisInsuranceService(
    IHisInsuranceRepository insurances,
    IHisInsuranceSource source,
    IUnitOfWork uow) : IHisInsuranceService
{
    public async Task<IReadOnlyList<HisInsuranceDto>> ListAsync(
        Guid clinicId, bool activeOnly = true, CancellationToken ct = default)
    {
        var rows = await insurances.ListByClinicAsync(clinicId, activeOnly, ct);
        return rows.Select(Map).ToList();
    }

    public async Task<HisInsuranceSyncResult> SyncAsync(Guid clinicId, CancellationToken ct = default)
    {
        var remote = await source.FetchInsurancesAsync(clinicId, sinceUtc: null, ct);
        var now = DateTime.UtcNow;
        var upserted = 0;
        var deactivated = 0;

        foreach (var row in remote)
        {
            var externalId = (row.ExternalId ?? "").Trim();
            if (externalId.Length == 0) continue;
            var title = (row.Title ?? "").Trim();
            if (title.Length == 0) title = row.Code?.Trim() is { Length: > 0 } c ? c : externalId;
            var code = string.IsNullOrWhiteSpace(row.Code) ? null : row.Code.Trim();

            var existing = await insurances.GetByClinicAndExternalIdAsync(clinicId, externalId, ct);
            if (existing is null)
            {
                // حذف‌شده را وارد نکن
                if (row.IsDeleted) continue;
                await insurances.AddAsync(new HisInsurance
                {
                    ClinicId = clinicId,
                    ExternalId = externalId,
                    Code = code,
                    Title = title,
                    IsActive = row.IsActive && !row.IsDeleted,
                    LastSyncedAt = now,
                    SourceSystem = "HIS",
                }, ct);
                upserted++;
                continue;
            }

            existing.Code = code;
            existing.Title = title;
            existing.LastSyncedAt = now;
            existing.UpdatedAt = now;
            // وضعیت هر sync از HIS بازنویسی می‌شود (فعال↔غیرفعال)
            var nextActive = !row.IsDeleted && row.IsActive;
            if (existing.IsActive && !nextActive)
                deactivated++;
            existing.IsActive = nextActive;
            upserted++;
        }

        await uow.SaveChangesAsync(ct);
        return new HisInsuranceSyncResult(upserted, deactivated);
    }

    private static HisInsuranceDto Map(HisInsurance x) =>
        new(x.Id, x.ExternalId, x.Code, x.Title, x.IsActive, x.LastSyncedAt);
}
