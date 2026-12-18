/*
 File: backend/src/Nabz.Application/Interfaces/IHisReceptionService.cs
 Description: UC-ADM-36 sync/list قرارداد؛ UC-SPC-22/ADM-37 list per بیمار
 Parent Dependencies: —
 */

namespace Nabz.Application.Interfaces;

public record HisReceptionDto(
    Guid Id,
    string ExternalReceptionId,
    string? NationalId,
    string FirstName,
    string LastName,
    string? PhoneRaw,
    string? GenderRaw,
    DateOnly? ReceptionDate,
    bool IsCancelled,
    Guid? PersonId,
    Guid? MatchedMemberId,
    DateTime? LastSyncedAt,
    string? HisInsuranceExternalId = null);

public record HisReceptionSyncResult(int Upserted, int Skipped, int LinkedPerson);

public interface IHisReceptionService
{
    Task<HisReceptionSyncResult> SyncAsync(
        Guid contractId, DateOnly? from, DateOnly? to, CancellationToken ct = default);

    Task<IReadOnlyList<HisReceptionDto>> ListAsync(
        Guid contractId,
        Guid? memberId = null,
        DateOnly? from = null,
        DateOnly? to = null,
        bool includeCancelled = false,
        CancellationToken ct = default);

    /// <summary>فقط‌خواندنی روی پرونده — کلید PersonId کلینیک (نه یک قرارداد).</summary>
    Task<IReadOnlyList<HisReceptionDto>> ListByPatientAsync(
        Guid patientId,
        DateOnly? from = null,
        DateOnly? to = null,
        bool includeCancelled = false,
        CancellationToken ct = default);
}
