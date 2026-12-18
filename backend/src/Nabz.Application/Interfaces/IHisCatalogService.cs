/*
 File: backend/src/Nabz.Application/Interfaces/IHisCatalogService.cs
 Description: UC-ADM-38 — sync/list کاتالوگ HIS؛ UC-ADM-39 — نتیجهٔ مراجعه (seed تا ویو غایب)
 Parent Dependencies: IHisInsuranceSource
 */

namespace Nabz.Application.Interfaces;

public record HisCatalogItemDto(
    Guid Id,
    string Kind,
    string ExternalId,
    string? Code,
    string Title,
    bool IsActive,
    string? ParentExternalId,
    string? SecondaryExternalId,
    DateTime? LastSyncedAt);

public record HisCatalogSyncResult(int Upserted, int Deactivated, IReadOnlyDictionary<string, int> ByKind);

public record HisCatalogSourceRow(
    string Kind,
    string ExternalId,
    string? Code,
    string Title,
    bool IsActive,
    string? ParentExternalId = null,
    string? SecondaryExternalId = null);

public record HisReceptionResultDto(
    Guid Id,
    string ExternalReceptionId,
    string ExternalLineId,
    string? ServiceExternalId,
    string Title,
    string? DomainRaw,
    string? StatusRaw,
    string? ValueRaw,
    DateTime? LastSyncedAt);

public record HisReceptionResultSourceRow(
    string ExternalReceptionId,
    string ExternalLineId,
    string? ServiceExternalId,
    string Title,
    string? DomainRaw,
    string? StatusRaw,
    string? ValueRaw);

public record HisReceptionResultSyncResult(int Upserted, string? Warning);

public interface IHisCatalogService
{
    Task<HisCatalogSyncResult> SyncAsync(Guid clinicId, CancellationToken ct = default);
    Task<IReadOnlyList<HisCatalogItemDto>> ListAsync(
        Guid clinicId, string? kind = null, bool activeOnly = true, CancellationToken ct = default);
}

public interface IHisReceptionResultService
{
    Task<HisReceptionResultSyncResult> SyncForReceptionAsync(
        Guid clinicId, string externalReceptionId, CancellationToken ct = default);
    Task<IReadOnlyList<HisReceptionResultDto>> ListByReceptionAsync(
        Guid clinicId, string externalReceptionId, CancellationToken ct = default);
    Task<IReadOnlyList<HisReceptionResultDto>> ListByPatientReceptionsAsync(
        Guid patientId, CancellationToken ct = default);
}