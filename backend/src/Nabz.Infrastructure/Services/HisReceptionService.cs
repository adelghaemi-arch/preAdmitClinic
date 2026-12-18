/*
 File: backend/src/Nabz.Infrastructure/Services/HisReceptionService.cs
 Description: UC-ADM-36 sync/list قرارداد؛ UC-SPC-22/ADM-37 list per بیمار؛ بدون Enrich
 Parent Dependencies: IHisReceptionRepository, IHisInsuranceSource, IContractRepository, IPatientRepository
 */

using Microsoft.Extensions.Options;
using Nabz.Application.Abstractions;
using Nabz.Application.Identity;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Application.Options;
using Nabz.Domain.Entities;

namespace Nabz.Infrastructure.Services;

public sealed class HisReceptionService(
    IContractRepository contracts,
    IPatientRepository patients,
    IHisReceptionRepository receptions,
    IHisInsuranceSource hisSource,
    IUnitOfWork uow,
    IOptions<HisIntegrationOptions> hisOptions) : IHisReceptionService
{
    public async Task<HisReceptionSyncResult> SyncAsync(
        Guid contractId, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, includeMembers: true, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        if (string.IsNullOrWhiteSpace(contract.HisInsuranceExternalId))
            throw new InvalidOperationException("اول قرارداد را به بیمه بیمارستان وصل کنید.");

        var insuranceExt = contract.HisInsuranceExternalId.Trim();
        // پیش‌فرض یک سال اخیر وقتی کلاینت from ندهد
        var fromDate = from ?? DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-365);
        var toDate = to;

        var remote = await hisSource.FetchReceptionsByInsuranceAsync(
            contract.ClinicId, insuranceExt, fromDate, toDate, ct);

        var max = Math.Clamp(hisOptions.Value.MaxReceptionsPerSync, 1, 50_000);
        if (remote.Count > max)
            throw new InvalidOperationException(
                $"تعداد مراجعات ({remote.Count}) از سقف مجاز ({max}) بیشتر است. بازهٔ تاریخ را کوتاه‌تر کنید.");

        var membersByNid = new Dictionary<string, ContractMember>(StringComparer.Ordinal);
        foreach (var m in contract.Members)
        {
            var key = IranNationalId.Normalize(m.Person.NationalId);
            if (IranNationalId.IsValid(key) && !membersByNid.ContainsKey(key))
                membersByNid[key] = m;
        }

        var upserted = 0;
        var skipped = 0;
        var linked = 0;
        var now = DateTime.UtcNow;

        foreach (var row in remote)
        {
            var rid = (row.ExternalReceptionId ?? "").Trim();
            if (rid.Length == 0)
            {
                skipped++;
                continue;
            }

            var entity = await receptions.GetByClinicInsuranceReceptionAsync(
                contract.ClinicId, insuranceExt, rid, ct);
            if (entity is null)
            {
                entity = new HisReception
                {
                    ClinicId = contract.ClinicId,
                    HisInsuranceExternalId = insuranceExt,
                    ExternalReceptionId = rid
                };
                await receptions.AddAsync(entity, ct);
            }

            entity.FirstName = row.FirstName ?? "";
            entity.LastName = row.LastName ?? "";
            entity.PhoneRaw = row.Phone;
            entity.GenderRaw = row.GenderRaw;
            entity.ReceptionDate = row.ReceptionDate;
            entity.IsCancelled = row.IsCancelled;
            entity.LastSyncedAt = now;
            entity.UpdatedAt = now;

            var nid = IranNationalId.Normalize(row.NationalId);
            entity.NationalId = string.IsNullOrWhiteSpace(nid) ? null : nid;
            if (IranNationalId.IsValid(nid) && membersByNid.TryGetValue(nid, out var member))
            {
                entity.PersonId = member.PersonId;
                linked++;
            }
            else
            {
                entity.PersonId = null;
            }

            upserted++;
        }

        await uow.SaveChangesAsync(ct);
        return new HisReceptionSyncResult(upserted, skipped, linked);
    }

    public async Task<IReadOnlyList<HisReceptionDto>> ListAsync(
        Guid contractId,
        Guid? memberId = null,
        DateOnly? from = null,
        DateOnly? to = null,
        bool includeCancelled = false,
        CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, includeMembers: true, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        if (string.IsNullOrWhiteSpace(contract.HisInsuranceExternalId))
            return [];

        string? nidFilter = null;
        Guid? memberPersonId = null;
        if (memberId is not null)
        {
            var member = contract.Members.FirstOrDefault(m => m.Id == memberId.Value);
            if (member is null) return [];
            nidFilter = IranNationalId.Normalize(member.Person.NationalId);
            memberPersonId = member.PersonId;
            if (!IranNationalId.IsValid(nidFilter))
                nidFilter = null;
        }

        var rows = await receptions.ListByClinicAndInsuranceAsync(
            contract.ClinicId,
            contract.HisInsuranceExternalId.Trim(),
            from,
            to,
            includeCancelled,
            nidFilter,
            ct);

        var memberByPerson = contract.Members
            .GroupBy(m => m.PersonId)
            .ToDictionary(g => g.Key, g => g.First().Id);

        return rows.Select(r =>
        {
            Guid? matchedMemberId = null;
            if (r.PersonId is { } pid && memberByPerson.TryGetValue(pid, out var mid))
                matchedMemberId = mid;
            else if (memberPersonId is not null && r.PersonId == memberPersonId)
                matchedMemberId = memberId;
            return new HisReceptionDto(
                r.Id, r.ExternalReceptionId, r.NationalId, r.FirstName, r.LastName,
                r.PhoneRaw, r.GenderRaw, r.ReceptionDate, r.IsCancelled,
                r.PersonId, matchedMemberId, r.LastSyncedAt, r.HisInsuranceExternalId);
        }).ToList();
    }

    public async Task<IReadOnlyList<HisReceptionDto>> ListByPatientAsync(
        Guid patientId,
        DateOnly? from = null,
        DateOnly? to = null,
        bool includeCancelled = false,
        CancellationToken ct = default)
    {
        var patient = await patients.GetByIdAsync(patientId, ct)
            ?? throw new InvalidOperationException("بیمار یافت نشد.");

        // دانهٔ نمایش: Person در کلینیک — همهٔ بیمه‌های همگام‌شده
        var rows = await receptions.ListByClinicPersonAsync(
            patient.ClinicId, patient.PersonId, from, to, includeCancelled, ct);

        return rows.Select(r => new HisReceptionDto(
            r.Id, r.ExternalReceptionId, r.NationalId, r.FirstName, r.LastName,
            r.PhoneRaw, r.GenderRaw, r.ReceptionDate, r.IsCancelled,
            r.PersonId, MatchedMemberId: null, r.LastSyncedAt, r.HisInsuranceExternalId)).ToList();
    }
}
