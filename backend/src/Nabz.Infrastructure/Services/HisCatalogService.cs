/*
 File: backend/src/Nabz.Infrastructure/Services/HisCatalogService.cs
 Description: UC-ADM-38 — همگام/فهرست کاتالوگ فقط‌خواندنی HIS
 Parent Dependencies: IHisCatalogRepository, IHisInsuranceSource, IUnitOfWork
 */

using Nabz.Application.Abstractions;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Domain.Entities;

namespace Nabz.Infrastructure.Services;

public sealed class HisCatalogService(
    IHisCatalogRepository catalog,
    IHisInsuranceSource source,
    IUnitOfWork uow) : IHisCatalogService
{
    public async Task<IReadOnlyList<HisCatalogItemDto>> ListAsync(
        Guid clinicId, string? kind = null, bool activeOnly = true, CancellationToken ct = default)
    {
        var rows = await catalog.ListByClinicAsync(clinicId, kind, activeOnly, ct);
        return rows.Select(Map).ToList();
    }

    public async Task<HisCatalogSyncResult> SyncAsync(Guid clinicId, CancellationToken ct = default)
    {
        var remote = await source.FetchCatalogAsync(clinicId, ct);
        var now = DateTime.UtcNow;
        var upserted = 0;
        var deactivated = 0;
        var byKind = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var row in remote)
        {
            var kind = (row.Kind ?? "").Trim();
            var externalId = (row.ExternalId ?? "").Trim();
            if (kind.Length == 0 || externalId.Length == 0) continue;

            var title = (row.Title ?? "").Trim();
            if (title.Length == 0) title = row.Code?.Trim() is { Length: > 0 } c ? c : externalId;
            var code = string.IsNullOrWhiteSpace(row.Code) ? null : row.Code.Trim();

            var existing = await catalog.GetByClinicKindExternalAsync(clinicId, kind, externalId, ct);
            if (existing is null)
            {
                await catalog.AddAsync(new HisCatalogItem
                {
                    ClinicId = clinicId,
                    Kind = kind,
                    ExternalId = externalId,
                    Code = code,
                    Title = title,
                    IsActive = row.IsActive,
                    ParentExternalId = NullIfEmpty(row.ParentExternalId),
                    SecondaryExternalId = NullIfEmpty(row.SecondaryExternalId),
                    LastSyncedAt = now,
                    SourceSystem = "HIS"
                }, ct);
                upserted++;
                byKind[kind] = byKind.GetValueOrDefault(kind) + 1;
                continue;
            }

            existing.Code = code;
            existing.Title = title;
            existing.ParentExternalId = NullIfEmpty(row.ParentExternalId);
            existing.SecondaryExternalId = NullIfEmpty(row.SecondaryExternalId);
            existing.LastSyncedAt = now;
            existing.UpdatedAt = now;
            if (existing.IsActive && !row.IsActive) deactivated++;
            existing.IsActive = row.IsActive;
            upserted++;
            byKind[kind] = byKind.GetValueOrDefault(kind) + 1;
        }

        await uow.SaveChangesAsync(ct);
        return new HisCatalogSyncResult(upserted, deactivated, byKind);
    }

    private static string? NullIfEmpty(string? s)
        => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static HisCatalogItemDto Map(HisCatalogItem x) =>
        new(x.Id, x.Kind, x.ExternalId, x.Code, x.Title, x.IsActive,
            x.ParentExternalId, x.SecondaryExternalId, x.LastSyncedAt);
}
