/*
 File: backend/tests/Nabz.Infrastructure.Tests/Fakes/FakeRepositories.cs
 Description: پیاده‌سازی in-memory تمام I*Repository برای تست unit
 Parent Dependencies: IRepositories.cs, InMemoryStore
 */

using Nabz.Application.Identity;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Domain.Entities;
using Nabz.Domain.Enums;

namespace Nabz.Infrastructure.Tests.Fakes;

public sealed class FakePersonRepository(InMemoryStore store) : IPersonRepository
{
    public Task<Person?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(store.Persons.FirstOrDefault(x => x.Id == id));

    public Task<Person?> GetByNationalIdAsync(string nationalId, CancellationToken ct = default)
        => Task.FromResult(store.Persons.FirstOrDefault(x => x.NationalId != null && x.NationalId == nationalId));

    public Task<List<Person>> ListByMobileAsync(string mobile, CancellationToken ct = default)
        => Task.FromResult(store.Persons.Where(x => x.Mobile == mobile).ToList());

    public Task AddAsync(Person person, CancellationToken ct = default)
    {
        store.Persons.Add(person);
        return Task.CompletedTask;
    }
}

public sealed class FakeUserRepository(InMemoryStore store) : IUserRepository
{
    private void HydratePerson(User? user)
    {
        if (user is null) return;
        user.Person = store.Persons.FirstOrDefault(p => p.Id == user.PersonId) ?? user.Person;
        user.Roles = store.Roles.Where(x => x.UserId == user.Id).ToList();
    }

    public Task<User?> GetByMobileAsync(string mobile, CancellationToken ct = default)
    {
        var personIds = store.Persons.Where(p => p.Mobile == mobile).Select(p => p.Id).ToHashSet();
        var user = store.Users.FirstOrDefault(x => personIds.Contains(x.PersonId));
        HydratePerson(user);
        return Task.FromResult(user);
    }

    public Task<List<User>> ListByMobileAsync(string mobile, CancellationToken ct = default)
    {
        var personIds = store.Persons.Where(p => p.Mobile == mobile).Select(p => p.Id).ToHashSet();
        var list = store.Users.Where(x => personIds.Contains(x.PersonId)).ToList();
        foreach (var u in list) HydratePerson(u);
        return Task.FromResult(list);
    }

    public Task<User?> GetByNationalIdAsync(string nationalId, CancellationToken ct = default)
    {
        var personId = store.Persons.FirstOrDefault(p => p.NationalId == nationalId)?.Id;
        var user = personId is null ? null : store.Users.FirstOrDefault(x => x.PersonId == personId);
        HydratePerson(user);
        return Task.FromResult(user);
    }

    public Task<User?> GetByPersonIdAsync(Guid personId, CancellationToken ct = default)
    {
        var user = store.Users.FirstOrDefault(x => x.PersonId == personId);
        HydratePerson(user);
        return Task.FromResult(user);
    }

    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var user = store.Users.FirstOrDefault(x => x.Id == id);
        HydratePerson(user);
        return Task.FromResult(user);
    }

    public Task AddAsync(User user, CancellationToken ct = default)
    {
        store.Users.Add(user);
        return Task.CompletedTask;
    }

    public Task<List<UserRoleAssignment>> ListRolesAsync(Guid userId, CancellationToken ct = default)
        => Task.FromResult(store.Roles.Where(x => x.UserId == userId).ToList());

    public void AddRole(UserRoleAssignment assignment) => store.Roles.Add(assignment);

    public Task<List<User>> ListUsersAsync(AppRole? excludeHavingRole = null, int take = 500, string? q = null, CancellationToken ct = default)
    {
        IEnumerable<User> query = store.Users;
        if (excludeHavingRole is AppRole excluded)
        {
            var excludedIds = store.Roles.Where(r => r.Role == excluded).Select(r => r.UserId).ToHashSet();
            query = query.Where(u => !excludedIds.Contains(u.Id));
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(u =>
            {
                HydratePerson(u);
                var full = $"{u.Person.FirstName} {u.Person.LastName}";
                return u.Person.FirstName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || u.Person.LastName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || full.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || u.Person.Mobile.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (u.Person.NationalId?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false);
            });
        }

        var list = query
            .Select(u =>
            {
                HydratePerson(u);
                return u;
            })
            .OrderBy(u => u.Person.LastName)
            .ThenBy(u => u.Person.FirstName)
            .Take(take)
            .ToList();
        return Task.FromResult(list);
    }

    public Task<(List<User> Items, int TotalCount)> ListUsersPagedAsync(
        AppRole? excludeHavingRole, int skip, int take, string? q, CancellationToken ct = default)
    {
        IEnumerable<User> query = store.Users;
        if (excludeHavingRole is AppRole excluded)
        {
            var excludedIds = store.Roles.Where(r => r.Role == excluded).Select(r => r.UserId).ToHashSet();
            query = query.Where(u => !excludedIds.Contains(u.Id));
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(u =>
            {
                HydratePerson(u);
                return u.Person.FirstName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || u.Person.LastName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || u.Person.Mobile.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (u.Person.NationalId?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false);
            });
        }
        var all = query.Select(u => { HydratePerson(u); return u; })
            .OrderBy(u => u.Person.LastName).ThenBy(u => u.Person.FirstName).ToList();
        return Task.FromResult((all.Skip(skip).Take(take).ToList(), all.Count));
    }
}

public sealed class FakeAuthRepository(InMemoryStore store) : IAuthRepository
{
    public Task AddOtpAsync(OtpChallenge challenge, CancellationToken ct = default)
    {
        store.Otps.Add(challenge);
        return Task.CompletedTask;
    }

    public Task<OtpChallenge?> GetLatestActiveOtpAsync(string mobile, string purpose, CancellationToken ct = default)
    {
        var otp = store.Otps
            .Where(x => x.Mobile == mobile && x.Purpose == purpose && !x.Consumed && x.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefault();
        return Task.FromResult(otp);
    }

    public Task AddSessionAsync(AuthSession session, CancellationToken ct = default)
    {
        store.Sessions.Add(session);
        return Task.CompletedTask;
    }

    public Task<AuthSession?> GetSessionByIdAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(store.Sessions.FirstOrDefault(x => x.Id == id));

    public Task<AuthSession?> GetActiveSessionByTokenHashAsync(string tokenHash, CancellationToken ct = default)
        => Task.FromResult(store.Sessions.FirstOrDefault(x => x.TokenHash == tokenHash && x.RevokedAt == null));

    public Task<List<AuthSession>> ListActiveSessionsAsync(Guid userId, CancellationToken ct = default)
        => Task.FromResult(store.Sessions.Where(x => x.UserId == userId && x.RevokedAt == null).ToList());


    public Task AddMultiSessionAlertAsync(MultiSessionAlert alert, CancellationToken ct = default)
    {
        store.Alerts.Add(alert);
        return Task.CompletedTask;
    }

    public Task<MultiSessionAlert?> GetMultiSessionAlertAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(store.Alerts.FirstOrDefault(x => x.Id == id));

    public Task<List<MultiSessionAlert>> ListMultiSessionAlertsAsync(FraudReviewStatus? status, int take, CancellationToken ct = default)
    {
        var q = store.Alerts.AsEnumerable();
        if (status.HasValue)
            q = q.Where(x => x.ReviewStatus == status);
        return Task.FromResult(q.OrderByDescending(x => x.CreatedAt).Take(take).ToList());
    }
}

public sealed class FakeClinicRepository(InMemoryStore store) : IClinicRepository
{
    public Task<Clinic?> GetCurrentAsync(CancellationToken ct = default)
        => Task.FromResult(store.Clinics.FirstOrDefault(x => x.IsCurrentTenant));

    public Task<Clinic?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(store.Clinics.FirstOrDefault(x => x.Id == id));

    public Task AddAsync(Clinic clinic, CancellationToken ct = default)
    {
        store.Clinics.Add(clinic);
        return Task.CompletedTask;
    }
}

public sealed class FakeClinicStationRepository(InMemoryStore store) : IClinicStationRepository
{
    public Task<List<ClinicStation>> ListByClinicAsync(Guid clinicId, bool activeOnly, CancellationToken ct = default)
    {
        var q = store.ClinicStations.Where(x => x.ClinicId == clinicId);
        if (activeOnly) q = q.Where(x => x.IsActive);
        return Task.FromResult(
            q.OrderBy(x => x.SortOrder).ThenBy(x => x.TitleFa).ToList());
    }

    public Task<ClinicStation?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(store.ClinicStations.FirstOrDefault(x => x.Id == id));

    public Task<ClinicStation?> GetByClinicAndCodeAsync(Guid clinicId, string code, CancellationToken ct = default)
        => Task.FromResult(store.ClinicStations.FirstOrDefault(x => x.ClinicId == clinicId && x.Code == code));

    public Task AddAsync(ClinicStation station, CancellationToken ct = default)
    {
        store.ClinicStations.Add(station);
        return Task.CompletedTask;
    }

    public Task<int> SyncPathwayStationTitlesAsync(string roomCode, string titleFa, CancellationToken ct = default)
    {
        var rows = store.PathwayStationDefs.Where(x => x.RoomCode == roomCode).ToList();
        foreach (var row in rows)
        {
            row.TitleFa = titleFa;
            row.UpdatedAt = DateTime.UtcNow;
        }
        return Task.FromResult(rows.Count);
    }
}

public sealed class FakeHisInsuranceRepository(InMemoryStore store) : IHisInsuranceRepository
{
    public Task<List<HisInsurance>> ListByClinicAsync(Guid clinicId, bool activeOnly, CancellationToken ct = default)
    {
        var q = store.HisInsurances.Where(x => x.ClinicId == clinicId);
        if (activeOnly) q = q.Where(x => x.IsActive);
        return Task.FromResult(q.OrderBy(x => x.Title).ThenBy(x => x.Code).ToList());
    }

    public Task<HisInsurance?> GetByClinicAndExternalIdAsync(Guid clinicId, string externalId, CancellationToken ct = default)
        => Task.FromResult(store.HisInsurances.FirstOrDefault(x => x.ClinicId == clinicId && x.ExternalId == externalId));

    public Task AddAsync(HisInsurance row, CancellationToken ct = default)
    {
        store.HisInsurances.Add(row);
        return Task.CompletedTask;
    }
}

public sealed class FakeHisExternalValueMapRepository(InMemoryStore store) : IHisExternalValueMapRepository
{
    public Task<HisExternalValueMap?> FindAsync(
        Guid clinicId, string domainKey, string externalValue, CancellationToken ct = default)
    {
        var key = domainKey.Trim().ToLowerInvariant();
        var ext = PersianTextNormalizer.NormalizeForHisMapKey(externalValue);
        if (ext.Length == 0) return Task.FromResult<HisExternalValueMap?>(null);
        var hit = store.HisExternalValueMaps.FirstOrDefault(x =>
            x.ClinicId == clinicId && x.DomainKey == key && x.ExternalValue == ext)
            ?? store.HisExternalValueMaps.FirstOrDefault(x =>
                x.ClinicId == clinicId && x.DomainKey == key
                && string.Equals(x.ExternalValue, ext, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(hit);
    }

    public Task AddAsync(HisExternalValueMap row, CancellationToken ct = default)
    {
        row.DomainKey = row.DomainKey.Trim().ToLowerInvariant();
        row.ExternalValue = PersianTextNormalizer.NormalizeForHisMapKey(row.ExternalValue);
        row.NabzValue = row.NabzValue.Trim();
        store.HisExternalValueMaps.Add(row);
        return Task.CompletedTask;
    }
}

public sealed class FakeHisPatientStagingRepository(InMemoryStore store) : IHisPatientStagingRepository
{
    public Task<HisPatientStaging?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var row = store.HisPatientStagings.FirstOrDefault(x => x.Id == id);
        if (row is not null && row.MatchedPersonId is Guid pid)
            row.MatchedPerson = store.Persons.FirstOrDefault(p => p.Id == pid);
        return Task.FromResult(row);
    }

    public Task<HisPatientStaging?> GetByClinicAndExternalIdAsync(
        Guid clinicId, string externalId, CancellationToken ct = default)
    {
        var row = store.HisPatientStagings.FirstOrDefault(x => x.ClinicId == clinicId && x.ExternalId == externalId);
        if (row is not null && row.MatchedPersonId is Guid pid)
            row.MatchedPerson = store.Persons.FirstOrDefault(p => p.Id == pid);
        return Task.FromResult(row);
    }

    public Task<List<HisPatientStaging>> ListByClinicAndInsuranceAsync(
        Guid clinicId, string hisInsuranceExternalId, CancellationToken ct = default)
    {
        var ext = hisInsuranceExternalId.Trim();
        var list = store.HisPatientStagings
            .Where(x => x.ClinicId == clinicId && x.HisInsuranceExternalId == ext)
            .OrderBy(x => x.LastName).ThenBy(x => x.FirstName)
            .ToList();
        foreach (var row in list)
        {
            if (row.MatchedPersonId is Guid pid)
                row.MatchedPerson = store.Persons.FirstOrDefault(p => p.Id == pid);
        }
        return Task.FromResult(list);
    }

    public Task AddAsync(HisPatientStaging row, CancellationToken ct = default)
    {
        store.HisPatientStagings.Add(row);
        return Task.CompletedTask;
    }
}

public sealed class FakeHisReceptionRepository(InMemoryStore store) : IHisReceptionRepository
{
    public Task<HisReception?> GetByClinicInsuranceReceptionAsync(
        Guid clinicId, string hisInsuranceExternalId, string externalReceptionId, CancellationToken ct = default)
    {
        var ins = hisInsuranceExternalId.Trim();
        var rid = externalReceptionId.Trim();
        var row = store.HisReceptions.FirstOrDefault(x =>
            x.ClinicId == clinicId
            && x.HisInsuranceExternalId == ins
            && x.ExternalReceptionId == rid);
        return Task.FromResult(row);
    }

    public Task<List<HisReception>> ListByClinicAndInsuranceAsync(
        Guid clinicId,
        string hisInsuranceExternalId,
        DateOnly? from,
        DateOnly? to,
        bool includeCancelled,
        string? nationalId = null,
        CancellationToken ct = default)
    {
        var ins = hisInsuranceExternalId.Trim();
        IEnumerable<HisReception> q = store.HisReceptions
            .Where(x => x.ClinicId == clinicId && x.HisInsuranceExternalId == ins);
        if (!includeCancelled)
            q = q.Where(x => !x.IsCancelled);
        if (from is not null)
            q = q.Where(x => x.ReceptionDate is null || x.ReceptionDate >= from);
        if (to is not null)
            q = q.Where(x => x.ReceptionDate is null || x.ReceptionDate <= to);
        if (!string.IsNullOrWhiteSpace(nationalId))
        {
            var nid = nationalId.Trim();
            q = q.Where(x => x.NationalId == nid);
        }
        return Task.FromResult(q
            .OrderByDescending(x => x.ReceptionDate)
            .ThenByDescending(x => x.ExternalReceptionId)
            .ToList());
    }

    public Task<List<HisReception>> ListByClinicPersonAsync(
        Guid clinicId,
        Guid personId,
        DateOnly? from,
        DateOnly? to,
        bool includeCancelled,
        CancellationToken ct = default)
    {
        IEnumerable<HisReception> q = store.HisReceptions
            .Where(x => x.ClinicId == clinicId && x.PersonId == personId);
        if (!includeCancelled)
            q = q.Where(x => !x.IsCancelled);
        if (from is not null)
            q = q.Where(x => x.ReceptionDate is null || x.ReceptionDate >= from);
        if (to is not null)
            q = q.Where(x => x.ReceptionDate is null || x.ReceptionDate <= to);
        return Task.FromResult(q
            .OrderByDescending(x => x.ReceptionDate)
            .ThenByDescending(x => x.ExternalReceptionId)
            .ToList());
    }

    public Task AddAsync(HisReception row, CancellationToken ct = default)
    {
        store.HisReceptions.Add(row);
        return Task.CompletedTask;
    }
}

public sealed class FakeHisCatalogRepository(InMemoryStore store) : IHisCatalogRepository
{
    public Task<HisCatalogItem?> GetByClinicKindExternalAsync(
        Guid clinicId, string kind, string externalId, CancellationToken ct = default)
    {
        var k = kind.Trim();
        var ext = externalId.Trim();
        return Task.FromResult(store.HisCatalogItems.FirstOrDefault(x =>
            x.ClinicId == clinicId && x.Kind == k && x.ExternalId == ext));
    }

    public Task<List<HisCatalogItem>> ListByClinicAsync(
        Guid clinicId, string? kind, bool activeOnly, CancellationToken ct = default)
    {
        IEnumerable<HisCatalogItem> q = store.HisCatalogItems.Where(x => x.ClinicId == clinicId);
        if (!string.IsNullOrWhiteSpace(kind))
        {
            var k = kind.Trim();
            q = q.Where(x => x.Kind == k);
        }
        if (activeOnly) q = q.Where(x => x.IsActive);
        return Task.FromResult(q.OrderBy(x => x.Kind).ThenBy(x => x.Title).ToList());
    }

    public Task AddAsync(HisCatalogItem row, CancellationToken ct = default)
    {
        store.HisCatalogItems.Add(row);
        return Task.CompletedTask;
    }
}

public sealed class FakeHisReceptionResultRepository(InMemoryStore store) : IHisReceptionResultRepository
{
    public Task<HisReceptionResult?> GetByClinicReceptionLineAsync(
        Guid clinicId, string externalReceptionId, string externalLineId, CancellationToken ct = default)
    {
        var rid = externalReceptionId.Trim();
        var lid = externalLineId.Trim();
        return Task.FromResult(store.HisReceptionResults.FirstOrDefault(x =>
            x.ClinicId == clinicId && x.ExternalReceptionId == rid && x.ExternalLineId == lid));
    }

    public Task<List<HisReceptionResult>> ListByClinicReceptionAsync(
        Guid clinicId, string externalReceptionId, CancellationToken ct = default)
    {
        var rid = externalReceptionId.Trim();
        return Task.FromResult(store.HisReceptionResults
            .Where(x => x.ClinicId == clinicId && x.ExternalReceptionId == rid)
            .OrderBy(x => x.Title)
            .ToList());
    }

    public Task<List<HisReceptionResult>> ListByClinicReceptionIdsAsync(
        Guid clinicId, IReadOnlyList<string> externalReceptionIds, CancellationToken ct = default)
    {
        var ids = externalReceptionIds.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToHashSet(StringComparer.Ordinal);
        return Task.FromResult(store.HisReceptionResults
            .Where(x => x.ClinicId == clinicId && ids.Contains(x.ExternalReceptionId))
            .OrderByDescending(x => x.ExternalReceptionId)
            .ThenBy(x => x.Title)
            .ToList());
    }

    public Task AddAsync(HisReceptionResult row, CancellationToken ct = default)
    {
        store.HisReceptionResults.Add(row);
        return Task.CompletedTask;
    }
}

public sealed class FakeContractRepository(InMemoryStore store) : IContractRepository
{
    private void HydratePerson(ContractMember? member)
    {
        if (member is null) return;
        member.Person = store.Persons.FirstOrDefault(p => p.Id == member.PersonId) ?? member.Person;
    }

    private void HydratePerson(ContractSupervisor? sup)
    {
        if (sup is null) return;
        sup.Person = store.Persons.FirstOrDefault(p => p.Id == sup.PersonId) ?? sup.Person;
    }

    public Task<CorporateContract?> GetByIdAsync(Guid id, bool includeMembers = false, CancellationToken ct = default)
    {
        var contract = store.Contracts.FirstOrDefault(x => x.Id == id);
        if (contract is null)
            return Task.FromResult<CorporateContract?>(null);

        contract.Supervisor = store.Supervisors.FirstOrDefault(s => s.ContractId == contract.Id);
        HydratePerson(contract.Supervisor);
        contract.PathwayRules = store.PathwayRules.Where(r => r.ContractId == contract.Id).ToList();
        if (includeMembers)
        {
            contract.Members = store.Members.Where(m => m.ContractId == contract.Id).ToList();
            foreach (var m in contract.Members) HydratePerson(m);
        }

        return Task.FromResult<CorporateContract?>(contract);
    }

    public Task<CorporateContract?> FindActiveByHisInsuranceExternalIdAsync(
        Guid clinicId, string hisInsuranceExternalId, Guid? excludeContractId = null, CancellationToken ct = default)
    {
        var ext = hisInsuranceExternalId.Trim();
        var hit = store.Contracts.FirstOrDefault(x =>
            x.ClinicId == clinicId
            && x.Status == ContractStatus.Active
            && x.HisInsuranceExternalId == ext
            && (excludeContractId is null || x.Id != excludeContractId));
        return Task.FromResult(hit);
    }

    public Task<List<CorporateContract>> ListByClinicAsync(Guid clinicId, CancellationToken ct = default)
    {
        var list = store.Contracts.Where(x => x.ClinicId == clinicId).ToList();
        foreach (var c in list)
        {
            c.Supervisor = store.Supervisors.FirstOrDefault(s => s.ContractId == c.Id);
            HydratePerson(c.Supervisor);
            // هم‌تراز EF: مسیرهای سلامتی در List هم لازم است تا ContractDto.PathwayRules خالی نماند
            c.PathwayRules = store.PathwayRules.Where(r => r.ContractId == c.Id).ToList();
            c.Members = store.Members.Where(m => m.ContractId == c.Id).ToList();
            foreach (var m in c.Members) HydratePerson(m);
        }

        return Task.FromResult(list);
    }

    public Task AddAsync(CorporateContract contract, CancellationToken ct = default)
    {
        store.Contracts.Add(contract);
        return Task.CompletedTask;
    }

    public Task<Dictionary<Guid, int>> CountMembersByContractIdsAsync(
        IReadOnlyList<Guid> contractIds, CancellationToken ct = default)
    {
        var dict = store.Members
            .Where(m => contractIds.Contains(m.ContractId))
            .GroupBy(m => m.ContractId)
            .ToDictionary(g => g.Key, g => g.Count());
        return Task.FromResult(dict);
    }

    public Task<(List<ContractMember> Items, int TotalCount)> ListMembersPagedAsync(
        Guid contractId, int skip, int take, string? q, CancellationToken ct = default)
    {
        IEnumerable<ContractMember> query = store.Members.Where(m => m.ContractId == contractId);
        foreach (var m in query) HydratePerson(m);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(m =>
                m.Person.FirstName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || m.Person.LastName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (m.Person.NationalId?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || m.Person.Mobile.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (m.PersonnelCode?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (m.Department?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }
        var all = query.OrderByDescending(m => m.CreatedAt).ToList();
        return Task.FromResult((all.Skip(skip).Take(take).ToList(), all.Count));
    }

    public Task<ContractMember?> GetMemberByIdAsync(Guid memberId, CancellationToken ct = default)
    {
        var member = store.Members.FirstOrDefault(x => x.Id == memberId);
        HydratePerson(member);
        return Task.FromResult(member);
    }

    public Task<ContractMember?> FindActiveMemberByNationalIdAsync(Guid clinicId, string nationalId, CancellationToken ct = default)
    {
        var member = store.Members
            .Select(m =>
            {
                HydratePerson(m);
                m.Contract = store.Contracts.FirstOrDefault(c => c.Id == m.ContractId);
                return m;
            })
            .Where(m => m.Person.NationalId == nationalId
                        && m.Contract is not null
                        && m.Contract.ClinicId == clinicId
                        && m.Contract.Status == ContractStatus.Active)
            .OrderByDescending(m => m.CreatedAt)
            .FirstOrDefault();
        return Task.FromResult(member);
    }

    public Task<List<ContractMember>> ListActiveMembersByPhoneAsync(Guid clinicId, string mobile, CancellationToken ct = default)
    {
        var list = store.Members
            .Select(m =>
            {
                HydratePerson(m);
                m.Contract = store.Contracts.FirstOrDefault(c => c.Id == m.ContractId);
                return m;
            })
            .Where(m => m.Contract is not null
                        && m.Contract.ClinicId == clinicId
                        && m.Contract.Status == ContractStatus.Active
                        && (m.Person.Mobile == mobile || m.IntroducedMobile == mobile))
            .OrderByDescending(m => m.CreatedAt)
            .ToList();
        return Task.FromResult(list);
    }

    public Task<List<ContractMembershipLink>> ListMembershipSummariesByNationalIdsAsync(
        IReadOnlyList<string> nationalIds, Guid? clinicIdFilter, bool includeInactive = false, CancellationToken ct = default)
    {
        var set = nationalIds.Where(n => !string.IsNullOrWhiteSpace(n)).ToHashSet(StringComparer.Ordinal);
        var list = store.Members
            .Select(m =>
            {
                HydratePerson(m);
                return m;
            })
            .Where(m => m.Person.NationalId != null && set.Contains(m.Person.NationalId))
            .Select(m =>
            {
                var c = store.Contracts.FirstOrDefault(x => x.Id == m.ContractId);
                if (c is null) return null;
                if (!includeInactive && c.Status != ContractStatus.Active) return null;
                if (clinicIdFilter is not null && c.ClinicId != clinicIdFilter) return null;
                return new ContractMembershipLink(m.Person.NationalId!, m.ContractId, c.Title, c.ClinicId, c.Status.ToString());
            })
            .Where(x => x is not null)
            .Cast<ContractMembershipLink>()
            .ToList();
        return Task.FromResult(list);
    }

    public Task<List<ContractTitleLink>> ListContractTitlesByIdsAsync(
        IReadOnlyList<Guid> contractIds, Guid? clinicIdFilter, bool includeInactive = false, CancellationToken ct = default)
    {
        var set = contractIds.ToHashSet();
        var list = store.Contracts
            .Where(c => set.Contains(c.Id)
                        && (clinicIdFilter is null || c.ClinicId == clinicIdFilter)
                        && (includeInactive || c.Status == ContractStatus.Active))
            .Select(c => new ContractTitleLink(c.Id, c.Title, c.ClinicId, c.Status.ToString()))
            .ToList();
        return Task.FromResult(list);
    }

    public Task<ContractMember?> GetMemberByInviteTokenAsync(string token, CancellationToken ct = default)
    {
        var member = store.Members.FirstOrDefault(x => x.InviteToken == token);
        HydratePerson(member);
        return Task.FromResult(member);
    }

    public Task AddMemberAsync(ContractMember member, CancellationToken ct = default)
    {
        store.Members.Add(member);
        return Task.CompletedTask;
    }

    public void RemoveMember(ContractMember member)
        => store.Members.Remove(member);

    public Task AddSmsLogAsync(ContractSmsLog log, CancellationToken ct = default)
    {
        store.ContractSmsLogs.Add(log);
        return Task.CompletedTask;
    }

    public Task<ContractSupervisor?> GetSupervisorByPhoneAsync(string phone, CancellationToken ct = default)
    {
        ContractSupervisor? sup = null;
        foreach (var s in store.Supervisors.Where(x => x.IsActive))
        {
            HydratePerson(s);
            if (s.Person.Mobile == phone)
            {
                sup = s;
                break;
            }
        }

        if (sup is null)
        {
            foreach (var c in store.Contracts)
            {
                var nav = c.Supervisor;
                if (nav is null || !nav.IsActive) continue;
                HydratePerson(nav);
                if (nav.Person.Mobile == phone)
                {
                    sup = nav;
                    if (!store.Supervisors.Contains(sup))
                        store.Supervisors.Add(sup);
                    break;
                }
            }
        }

        if (sup is not null)
        {
            HydratePerson(sup);
            sup.Contract = store.Contracts.First(c => c.Id == sup.ContractId);
        }

        return Task.FromResult(sup);
    }

    public void RemovePathwayRules(IEnumerable<ContractPathwayRule> rules)
    {
        foreach (var rule in rules)
            store.PathwayRules.Remove(rule);
    }

    public Task<ContractPathwayRule?> GetPathwayRuleByIdAsync(Guid ruleId, CancellationToken ct = default)
        => Task.FromResult(store.PathwayRules.FirstOrDefault(x => x.Id == ruleId));

    public Task<List<ContractPathwayRule>> ListPathwayRulesByLibraryPathwayIdAsync(Guid libraryPathwayId, CancellationToken ct = default)
        => Task.FromResult(store.PathwayRules.Where(x => x.LibraryPathwayId == libraryPathwayId).ToList());

    public Task AddPathwayRuleAsync(ContractPathwayRule rule, CancellationToken ct = default)
    {
        if (!store.PathwayRules.Contains(rule))
            store.PathwayRules.Add(rule);
        return Task.CompletedTask;
    }
}

public sealed class FakePathwayCatalogRepository(InMemoryStore store) : IPathwayCatalogRepository
{
    private void HydrateStations(PathwayDefinition? def)
    {
        if (def is null) return;
        def.Stations = store.PathwayStationDefs
            .Where(s => s.PathwayDefinitionId == def.Id)
            .OrderBy(s => s.StepOrder)
            .ToList();
    }

    public Task<PathwayDefinition?> GetByIdAsync(Guid id, bool includeStations = true, CancellationToken ct = default)
    {
        var def = store.PathwayDefinitions.FirstOrDefault(x => x.Id == id);
        if (includeStations) HydrateStations(def);
        return Task.FromResult(def);
    }

    public Task<PathwayDefinition?> GetByCodeAsync(string code, bool includeStations = true, CancellationToken ct = default)
    {
        var def = store.PathwayDefinitions.FirstOrDefault(x => x.Code == code);
        if (includeStations) HydrateStations(def);
        return Task.FromResult(def);
    }

    public Task<PathwayStationDef?> GetStationByIdAsync(Guid stationDefId, CancellationToken ct = default)
        => Task.FromResult(store.PathwayStationDefs.FirstOrDefault(x => x.Id == stationDefId));

    public Task<List<PathwayDefinition>> ListActiveAsync(CancellationToken ct = default)
    {
        var list = store.PathwayDefinitions.Where(x => x.IsActive).OrderBy(x => x.Code).ToList();
        foreach (var def in list) HydrateStations(def);
        return Task.FromResult(list);
    }

    public Task<List<PathwayDefinition>> ListAsync(string? query, bool libraryOnly, int take, CancellationToken ct = default)
    {
        IEnumerable<PathwayDefinition> q = store.PathwayDefinitions;
        if (libraryOnly) q = q.Where(x => x.IsInLibrary);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var t = query.Trim();
            q = q.Where(x =>
                x.Title.Contains(t, StringComparison.OrdinalIgnoreCase)
                || x.Code.Contains(t, StringComparison.OrdinalIgnoreCase)
                || (x.Description?.Contains(t, StringComparison.OrdinalIgnoreCase) ?? false)
                || x.JobCategory.Contains(t, StringComparison.OrdinalIgnoreCase)
                || x.Gender.Contains(t, StringComparison.OrdinalIgnoreCase));
        }
        var list = q.OrderBy(x => x.Code).Take(take).ToList();
        foreach (var def in list) HydrateStations(def);
        return Task.FromResult(list);
    }

    public Task<int> CountAsync(CancellationToken ct = default)
        => Task.FromResult(store.PathwayDefinitions.Count);

    public Task AddAsync(PathwayDefinition def, CancellationToken ct = default)
    {
        store.PathwayDefinitions.Add(def);
        foreach (var s in def.Stations)
        {
            s.PathwayDefinitionId = def.Id;
            if (!store.PathwayStationDefs.Contains(s))
                store.PathwayStationDefs.Add(s);
        }
        return Task.CompletedTask;
    }

    public void Remove(PathwayDefinition def)
    {
        store.PathwayStationDefs.RemoveAll(s => s.PathwayDefinitionId == def.Id);
        store.PathwayDefinitions.Remove(def);
    }

    public void RemoveRange(IEnumerable<PathwayDefinition> defs)
    {
        foreach (var def in defs.ToList())
            Remove(def);
    }

    public void RemoveStations(IEnumerable<PathwayStationDef> stations)
    {
        foreach (var s in stations.ToList())
            store.PathwayStationDefs.Remove(s);
    }

    public Task<int> CountAttachedContractsAsync(Guid pathwayId, CancellationToken ct = default)
        => Task.FromResult(store.PathwayRules.Where(x => x.LibraryPathwayId == pathwayId).Select(x => x.ContractId).Distinct().Count());

    public Task<(int ActiveMatched, int PreviouslyUsed)> CountMemberUsageAsync(Guid pathwayId, CancellationToken ct = default)
    {
        var titlesByContract = store.PathwayRules
            .Where(r => r.LibraryPathwayId == pathwayId)
            .GroupBy(r => r.ContractId)
            .ToDictionary(g => g.Key, g => g.Select(r => r.Title).ToHashSet(StringComparer.Ordinal));

        var matched = store.Members.Where(m =>
            titlesByContract.TryGetValue(m.ContractId, out var titles)
            && m.MatchedPathwayTitle is not null
            && titles.Contains(m.MatchedPathwayTitle));

        var active = matched.Count(m => m.OnboardingStage != OnboardingStage.Completed);
        var previously = matched.Count(m => m.OnboardingStage == OnboardingStage.Completed);
        return Task.FromResult((active, previously));
    }

    public Task<List<PatientPathwayStationProgress>> ListProgressByPatientAsync(Guid patientId, CancellationToken ct = default)
        => Task.FromResult(store.PathwayStationProgress.Where(x => x.PatientId == patientId).ToList());

    public Task<PatientPathwayStationProgress?> GetProgressAsync(Guid patientId, Guid stationDefId, CancellationToken ct = default)
        => Task.FromResult(store.PathwayStationProgress
            .FirstOrDefault(x => x.PatientId == patientId && x.PathwayStationDefId == stationDefId));

    public Task AddProgressAsync(PatientPathwayStationProgress progress, CancellationToken ct = default)
    {
        store.PathwayStationProgress.Add(progress);
        return Task.CompletedTask;
    }
}

public sealed class FakePatientRepository(InMemoryStore store) : IPatientRepository
{
    private void HydratePerson(Patient? patient)
    {
        if (patient is null) return;
        patient.Person = store.Persons.FirstOrDefault(p => p.Id == patient.PersonId) ?? patient.Person;
    }

    public Task<Patient?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var patient = store.Patients.FirstOrDefault(x => x.Id == id);
        HydratePerson(patient);
        return Task.FromResult(patient);
    }

    public Task<Patient?> GetByNationalIdAsync(string nationalId, Guid clinicId, CancellationToken ct = default)
    {
        var patient = store.Patients
            .Where(x => x.ClinicId == clinicId)
            .Select(p =>
            {
                HydratePerson(p);
                return p;
            })
            .FirstOrDefault(x => x.Person.NationalId == nationalId);
        return Task.FromResult(patient);
    }

    public Task<Patient?> GetByPersonIdAsync(Guid personId, Guid clinicId, CancellationToken ct = default)
    {
        var patient = store.Patients.FirstOrDefault(x => x.ClinicId == clinicId && x.PersonId == personId);
        HydratePerson(patient);
        return Task.FromResult(patient);
    }

    public Task<Patient?> GetByOwnerUserIdAsync(Guid userId, CancellationToken ct = default)
    {
        var patient = store.Patients.FirstOrDefault(x => x.OwnerUserId == userId);
        HydratePerson(patient);
        return Task.FromResult(patient);
    }

    public Task<Patient?> GetByQrTokenAsync(string qrToken, CancellationToken ct = default)
    {
        var token = (qrToken ?? "").Trim();
        var patient = store.Patients.FirstOrDefault(x =>
            !string.IsNullOrWhiteSpace(x.QrToken) && x.QrToken == token);
        HydratePerson(patient);
        return Task.FromResult(patient);
    }

    public Task<Dictionary<Guid, Guid>> MapPatientIdsByOwnerUserIdsAsync(
        IReadOnlyList<Guid> userIds, CancellationToken ct = default)
    {
        var map = store.Patients
            .Where(x => x.OwnerUserId is Guid oid && userIds.Contains(oid))
            .GroupBy(x => x.OwnerUserId!.Value)
            .ToDictionary(g => g.Key, g => g.First().Id);
        return Task.FromResult(map);
    }

    public Task<Patient?> GetByPhoneAsync(string phone, Guid clinicId, CancellationToken ct = default)
    {
        var patient = store.Patients
            .Where(x => x.ClinicId == clinicId)
            .Select(p =>
            {
                HydratePerson(p);
                return p;
            })
            .FirstOrDefault(x => x.Person.Mobile == phone);
        return Task.FromResult(patient);
    }

    public Task<List<Patient>> ListByPhoneAsync(string phone, Guid clinicId, CancellationToken ct = default)
    {
        var list = store.Patients
            .Where(x => x.ClinicId == clinicId)
            .Select(p =>
            {
                HydratePerson(p);
                return p;
            })
            .Where(x => x.Person.Mobile == phone)
            .ToList();
        return Task.FromResult(list);
    }

    public Task<List<Patient>> SearchAsync(Guid clinicId, string? query, int take, CancellationToken ct = default)
    {
        var q = store.Patients.Where(x => x.ClinicId == clinicId).Select(p =>
        {
            HydratePerson(p);
            return p;
        });
        if (!string.IsNullOrWhiteSpace(query))
        {
            var t = query.Trim();
            q = q.Where(x => x.Person.FirstName.Contains(t) || x.Person.LastName.Contains(t)
                || (x.Person.FirstName + " " + x.Person.LastName).Contains(t)
                || (x.Person.NationalId != null && x.Person.NationalId.Contains(t))
                || x.Person.Mobile.Contains(t));
        }

        return Task.FromResult(q.OrderBy(x => x.Person.LastName).ThenBy(x => x.Person.FirstName).Take(take).ToList());
    }

    public Task AddAsync(Patient patient, CancellationToken ct = default)
    {
        store.Patients.Add(patient);
        return Task.CompletedTask;
    }

    public Task<SpecialistChartReadModel?> GetChartReadModelAsync(Guid patientId, CancellationToken ct = default)
        => Task.FromResult(store.ChartReadModels.FirstOrDefault(x => x.PatientId == patientId));

    public Task UpsertChartReadModelAsync(SpecialistChartReadModel row, CancellationToken ct = default)
    {
        var existing = store.ChartReadModels.FirstOrDefault(x => x.PatientId == row.PatientId);
        if (existing is null) store.ChartReadModels.Add(row);
        else
        {
            existing.ChartJson = row.ChartJson;
            existing.BuiltAt = row.BuiltAt;
            existing.ClinicId = row.ClinicId;
            existing.SchemaVersion = row.SchemaVersion;
        }
        return Task.CompletedTask;
    }

    public Task DeleteChartReadModelAsync(Guid patientId, CancellationToken ct = default)
    {
        store.ChartReadModels.RemoveAll(x => x.PatientId == patientId);
        return Task.CompletedTask;
    }

    public Task<List<Guid>> ListPatientIdsNeedingChartRebuildAsync(int schemaVersion, int take, CancellationToken ct = default)
    {
        var limit = Math.Clamp(take, 1, 200);
        var ids = store.Patients
            .Where(p =>
            {
                var r = store.ChartReadModels.FirstOrDefault(x => x.PatientId == p.Id);
                return r is null || r.SchemaVersion != schemaVersion || r.BuiltAt < p.UpdatedAt;
            })
            .OrderByDescending(p => p.UpdatedAt)
            .Select(p => p.Id)
            .Take(limit)
            .ToList();
        return Task.FromResult(ids);
    }
}

public sealed class FakeFormChannelPointerRepository(InMemoryStore store) : IFormChannelPointerRepository
{
    public Task<FormChannelPointer?> GetAsync(Guid clinicId, FormKind kind, string code, CancellationToken ct = default)
        => Task.FromResult(store.FormChannelPointers.FirstOrDefault(
            x => x.ClinicId == clinicId && x.Kind == kind && x.Code == code));

    public Task<List<FormChannelPointer>> ListByClinicAsync(Guid clinicId, FormKind kind, CancellationToken ct = default)
        => Task.FromResult(store.FormChannelPointers.Where(x => x.ClinicId == clinicId && x.Kind == kind).ToList());

    public Task AddAsync(FormChannelPointer pointer, CancellationToken ct = default)
    {
        store.FormChannelPointers.Add(pointer);
        return Task.CompletedTask;
    }
}

public sealed class FakeFormRepository(InMemoryStore store) : IFormRepository
{
    private void AttachStructure(FormDefinition form)
    {
        form.Sections = store.FormSections.Where(s => s.FormId == form.Id).ToList();
        form.Items = store.FormItems.Where(i => i.FormId == form.Id).ToList();
    }

    public Task<FormDefinition?> GetByIdAsync(Guid id, bool includeStructure = true, CancellationToken ct = default)
    {
        var form = store.Forms.FirstOrDefault(x => x.Id == id);
        if (form is not null && includeStructure)
            AttachStructure(form);
        return Task.FromResult(form);
    }

    public async Task<FormDefinition?> ResolveByChannelAsync(
        Guid clinicId, FormKind kind, string code, FormChannel channel, bool includeStructure = true, CancellationToken ct = default)
    {
        var ptr = store.FormChannelPointers.FirstOrDefault(
            x => x.ClinicId == clinicId && x.Kind == kind && x.Code == code);
        var targetId = channel == FormChannel.Preview ? ptr?.PreviewFormDefinitionId : ptr?.ActiveFormDefinitionId;
        if (targetId is Guid id)
            return await GetByIdAsync(id, includeStructure, ct);

        // قبل از ست pointer در seed: بالاترین نسخهٔ Published همان کد
        var form = store.Forms
            .Where(x => x.ClinicId == clinicId && x.Kind == kind && x.Code == code && x.OwnerUserId == null
                        && x.Status == FormPublishStatus.Published)
            .OrderByDescending(x => x.Version)
            .FirstOrDefault();
        if (form is not null && includeStructure)
            AttachStructure(form);
        return form;
    }

    public Task<List<FormDefinition>> ListChannelFormsAsync(
        Guid clinicId, FormKind kind, FormChannel channel, bool includeStructure = true, CancellationToken ct = default)
    {
        var ids = store.FormChannelPointers
            .Where(x => x.ClinicId == clinicId && x.Kind == kind)
            .Select(p => channel == FormChannel.Preview ? p.PreviewFormDefinitionId : p.ActiveFormDefinitionId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();
        if (ids.Count == 0)
            return Task.FromResult(new List<FormDefinition>());

        var list = store.Forms.Where(x => ids.Contains(x.Id)).OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToList();
        if (includeStructure)
        {
            foreach (var form in list)
                AttachStructure(form);
        }

        return Task.FromResult(list);
    }

    public Task<int> GetMaxVersionAsync(Guid clinicId, FormKind kind, string code, CancellationToken ct = default)
    {
        var max = store.Forms
            .Where(x => x.ClinicId == clinicId && x.Kind == kind && x.Code == code && x.OwnerUserId == null)
            .Select(x => (int?)x.Version)
            .Max();
        return Task.FromResult(max ?? 0);
    }

    public Task<List<FormDefinition>> ListVersionsByCodeAsync(
        Guid clinicId, FormKind kind, string code, bool includeStructure = false, CancellationToken ct = default)
    {
        var list = store.Forms
            .Where(x => x.ClinicId == clinicId && x.Kind == kind && x.Code == code && x.OwnerUserId == null)
            .OrderByDescending(x => x.Version)
            .ToList();
        if (includeStructure)
        {
            foreach (var form in list)
                AttachStructure(form);
        }

        return Task.FromResult(list);
    }

    public Task<List<FormDefinition>> ListByClinicAsync(Guid clinicId, FormKind kind = FormKind.PreAdmit, CancellationToken ct = default)
        => Task.FromResult(store.Forms.Where(x => x.ClinicId == clinicId && x.Kind == kind)
            .OrderBy(x => x.SortOrder).ToList());

    public Task<List<FormDefinition>> ListByClinicWithStructureAsync(Guid clinicId, FormKind kind = FormKind.PreAdmit, CancellationToken ct = default)
    {
        var list = store.Forms.Where(x => x.ClinicId == clinicId && x.Kind == kind)
            .OrderBy(x => x.SortOrder).ToList();
        foreach (var form in list) AttachStructure(form);
        return Task.FromResult(list);
    }

    public Task AddAsync(FormDefinition form, CancellationToken ct = default)
    {
        store.Forms.Add(form);
        return Task.CompletedTask;
    }

    public Task<FormResponse?> GetResponseAsync(
        Guid patientId, Guid formId, CancellationToken ct = default, bool includeAnswers = true)
    {
        var response = store.Responses.FirstOrDefault(x =>
            x.PatientId == patientId && x.FormId == formId
            && x.AuthorUserId == null && x.VisitId == null);
        if (response is not null && includeAnswers)
            response.Answers = store.FormAnswers.Where(a => a.ResponseId == response.Id).ToList();
        return Task.FromResult(response);
    }

    public Task<FormResponse?> GetLatestSubmittedPreadmitAsync(
        Guid patientId, string? formCode = null, CancellationToken ct = default, bool includeAnswers = true)
    {
        var q = store.Responses.Where(x =>
            x.PatientId == patientId
            && x.AuthorUserId == null
            && x.VisitId == null
            && x.Status == FormResponseStatus.Submitted);
        if (!string.IsNullOrWhiteSpace(formCode))
        {
            var code = formCode.Trim();
            q = q.Where(x =>
                string.Equals(x.FormCode, code, StringComparison.OrdinalIgnoreCase)
                || (store.Forms.FirstOrDefault(f => f.Id == x.FormId) is { } form
                    && string.Equals(form.Code, code, StringComparison.OrdinalIgnoreCase)));
        }
        var response = q.OrderByDescending(x => x.SubmittedAt ?? x.UpdatedAt).FirstOrDefault();
        if (response is not null && includeAnswers)
            response.Answers = store.FormAnswers.Where(a => a.ResponseId == response.Id).ToList();
        return Task.FromResult(response);
    }

    public Task AddResponseAsync(FormResponse response, CancellationToken ct = default)
    {
        store.Responses.Add(response);
        return Task.CompletedTask;
    }

    public Task AddAnswerAsync(FormAnswer answer, CancellationToken ct = default)
    {
        if (!store.FormAnswers.Contains(answer))
            store.FormAnswers.Add(answer);
        var response = store.Responses.FirstOrDefault(r => r.Id == answer.ResponseId);
        if (response is not null && !response.Answers.Contains(answer))
            response.Answers.Add(answer);
        return Task.CompletedTask;
    }

    public void RemoveAnswers(IEnumerable<FormAnswer> answers)
    {
        foreach (var answer in answers)
        {
            store.FormAnswers.Remove(answer);
            foreach (var response in store.Responses)
                response.Answers.Remove(answer);
        }
    }
}

public sealed class FakeClinicalFormRepository(InMemoryStore store) : IClinicalFormRepository
{
    private void AttachStructure(FormDefinition form)
    {
        form.Sections = store.FormSections.Where(s => s.FormId == form.Id).ToList();
        form.Items = store.FormItems.Where(i => i.FormId == form.Id).ToList();
    }

    public Task<FormDefinition?> GetDefinitionAsync(Guid id, bool includeStructure = true, CancellationToken ct = default)
    {
        var form = store.Forms.FirstOrDefault(x => x.Id == id && x.Kind == FormKind.Clinical);
        if (form is not null && includeStructure) AttachStructure(form);
        return Task.FromResult(form);
    }

    public async Task<FormDefinition?> ResolveByChannelAsync(
        Guid clinicId, string code, FormChannel channel, bool includeStructure = true, CancellationToken ct = default)
    {
        var ptr = store.FormChannelPointers.FirstOrDefault(
            x => x.ClinicId == clinicId && x.Kind == FormKind.Clinical && x.Code == code);
        var targetId = channel == FormChannel.Preview ? ptr?.PreviewFormDefinitionId : ptr?.ActiveFormDefinitionId;
        if (targetId is Guid id)
            return await GetDefinitionAsync(id, includeStructure, ct);

        var form = store.Forms
            .Where(x => x.ClinicId == clinicId && x.Kind == FormKind.Clinical && x.Code == code && x.OwnerUserId == null
                        && x.Status == FormPublishStatus.Published)
            .OrderByDescending(x => x.Version)
            .FirstOrDefault();
        if (form is not null && includeStructure)
            AttachStructure(form);
        return form;
    }

    public Task<List<FormDefinition>> ListChannelFormsAsync(
        Guid clinicId, FormChannel channel, bool includeStructure = true, CancellationToken ct = default)
    {
        var ids = store.FormChannelPointers
            .Where(x => x.ClinicId == clinicId && x.Kind == FormKind.Clinical)
            .Select(p => channel == FormChannel.Preview ? p.PreviewFormDefinitionId : p.ActiveFormDefinitionId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();
        if (ids.Count == 0)
            return Task.FromResult(new List<FormDefinition>());

        var list = store.Forms
            .Where(x => ids.Contains(x.Id) && x.Kind == FormKind.Clinical)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Code)
            .ToList();
        if (includeStructure)
        {
            foreach (var form in list)
                AttachStructure(form);
        }

        return Task.FromResult(list);
    }

    public Task<int> GetMaxVersionAsync(Guid clinicId, string code, CancellationToken ct = default)
    {
        var max = store.Forms
            .Where(x => x.ClinicId == clinicId && x.Kind == FormKind.Clinical && x.Code == code && x.OwnerUserId == null)
            .Select(x => (int?)x.Version)
            .Max();
        return Task.FromResult(max ?? 0);
    }

    public Task<List<FormDefinition>> ListVersionsByCodeAsync(
        Guid clinicId, string code, bool includeStructure = false, CancellationToken ct = default)
    {
        var list = store.Forms
            .Where(x => x.ClinicId == clinicId && x.Kind == FormKind.Clinical && x.Code == code && x.OwnerUserId == null)
            .OrderByDescending(x => x.Version)
            .ToList();
        if (includeStructure)
        {
            foreach (var form in list)
                AttachStructure(form);
        }

        return Task.FromResult(list);
    }

    public Task<List<FormDefinition>> ListClinicalCatalogAsync(
        Guid clinicId, Guid? specialistUserId, bool includePeerDrafts, CancellationToken ct = default)
    {
        IEnumerable<FormDefinition> q = store.Forms.Where(x => x.ClinicId == clinicId && x.Kind == FormKind.Clinical);
        if (specialistUserId is Guid uid)
        {
            q = q.Where(x =>
                x.OwnerScope == FormOwnerScope.Clinic
                || x.OwnerUserId == uid
                || (x.OwnerScope == FormOwnerScope.Specialist
                    && x.OwnerUserId != uid
                    && (includePeerDrafts || x.Status == FormPublishStatus.Published)));
        }
        else
        {
            q = q.Where(x =>
                x.OwnerScope == FormOwnerScope.Clinic
                || x.Status == FormPublishStatus.Published
                || includePeerDrafts);
        }

        var list = q.OrderBy(x => x.SortOrder).ThenBy(x => x.Title).ToList();
        foreach (var f in list) AttachStructure(f);
        return Task.FromResult(list);
    }

    public Task AddDefinitionAsync(FormDefinition form, CancellationToken ct = default)
    {
        store.Forms.Add(form);
        return Task.CompletedTask;
    }

    public Task<ClinicalVisit?> GetOpenVisitAsync(Guid clinicId, Guid patientId, CancellationToken ct = default)
        => Task.FromResult(store.ClinicalVisits.FirstOrDefault(
            x => x.ClinicId == clinicId && x.PatientId == patientId && x.ClosedAt == null));

    public Task<ClinicalVisit?> GetVisitAsync(Guid visitId, CancellationToken ct = default)
        => Task.FromResult(store.ClinicalVisits.FirstOrDefault(x => x.Id == visitId));

    public Task AddVisitAsync(ClinicalVisit visit, CancellationToken ct = default)
    {
        store.ClinicalVisits.Add(visit);
        return Task.CompletedTask;
    }

    public Task<List<FormResponse>> ListVisitResponsesAsync(Guid visitId, CancellationToken ct = default)
    {
        var list = store.Responses.Where(x => x.VisitId == visitId).OrderByDescending(x => x.UpdatedAt).ToList();
        foreach (var r in list)
        {
            r.Answers = store.FormAnswers.Where(a => a.ResponseId == r.Id).ToList();
            r.Form = store.Forms.FirstOrDefault(f => f.Id == r.FormId)!;
            if (r.Form is not null) AttachStructure(r.Form);
        }
        return Task.FromResult(list);
    }

    public Task<List<FormResponse>> ListVisitResponseStampsAsync(Guid visitId, CancellationToken ct = default)
        => Task.FromResult(
            store.Responses.Where(x => x.VisitId == visitId).OrderByDescending(x => x.UpdatedAt).ToList());

    public Task<FormResponse?> GetResponseWithChartStructureAsync(Guid responseId, CancellationToken ct = default)
    {
        var response = store.Responses.FirstOrDefault(x => x.Id == responseId);
        if (response is null) return Task.FromResult<FormResponse?>(null);
        response.Answers = store.FormAnswers.Where(a => a.ResponseId == response.Id).ToList();
        response.Form = store.Forms.FirstOrDefault(f => f.Id == response.FormId)!;
        if (response.Form is not null) AttachStructure(response.Form);
        return Task.FromResult<FormResponse?>(response);
    }

    public Task<List<ClinicalChartSummaryReadModel>> ListClinicalSummaryReadModelsByVisitAsync(
        Guid visitId, CancellationToken ct = default)
        => Task.FromResult(store.ClinicalSummaryReadModels.Where(x => x.VisitId == visitId).ToList());

    public Task UpsertClinicalSummaryReadModelAsync(ClinicalChartSummaryReadModel row, CancellationToken ct = default)
    {
        var existing = store.ClinicalSummaryReadModels.FirstOrDefault(x => x.ResponseId == row.ResponseId);
        if (existing is null)
            store.ClinicalSummaryReadModels.Add(row);
        else
        {
            existing.PatientId = row.PatientId;
            existing.ClinicId = row.ClinicId;
            existing.VisitId = row.VisitId;
            existing.FormId = row.FormId;
            existing.FormCode = row.FormCode;
            existing.FormTitle = row.FormTitle;
            existing.AuthorUserId = row.AuthorUserId;
            existing.Status = row.Status;
            existing.SubmittedAt = row.SubmittedAt;
            existing.FilledCount = row.FilledCount;
            existing.ItemCount = row.ItemCount;
            existing.SpecialCount = row.SpecialCount;
            existing.RedFlagCount = row.RedFlagCount;
            existing.SummaryJson = row.SummaryJson;
            existing.SchemaVersion = row.SchemaVersion;
            existing.BuiltAt = row.BuiltAt;
            existing.SourceUpdatedAt = row.SourceUpdatedAt;
            existing.UpdatedAt = DateTime.UtcNow;
        }
        return Task.CompletedTask;
    }

    public Task<List<Guid>> ListResponseIdsNeedingClinicalSummaryRebuildAsync(
        int schemaVersion, int take, CancellationToken ct = default)
    {
        var limit = Math.Clamp(take, 1, 200);
        var ids = store.Responses
            .Where(r => r.VisitId != null)
            .Where(r =>
            {
                var s = store.ClinicalSummaryReadModels.FirstOrDefault(x => x.ResponseId == r.Id);
                return s is null || s.SchemaVersion != schemaVersion || s.SourceUpdatedAt < r.UpdatedAt;
            })
            .OrderByDescending(r => r.UpdatedAt)
            .Select(r => r.Id)
            .Take(limit)
            .ToList();
        return Task.FromResult(ids);
    }

    public Task<List<Guid>> ListResponseIdsByFormIdAsync(Guid formId, CancellationToken ct = default)
        => Task.FromResult(
            store.Responses.Where(x => x.FormId == formId && x.VisitId != null).Select(x => x.Id).ToList());

    public Task<FormResponse?> GetClinicalResponseAsync(
        Guid patientId, Guid formId, Guid authorUserId, Guid visitId, CancellationToken ct = default)
    {
        var response = store.Responses.FirstOrDefault(x =>
            x.PatientId == patientId && x.FormId == formId
            && x.AuthorUserId == authorUserId && x.VisitId == visitId);
        if (response is not null)
            response.Answers = store.FormAnswers.Where(a => a.ResponseId == response.Id).ToList();
        return Task.FromResult(response);
    }

    public Task<List<FormResponse>> ListVisitResponsesByAuthorAsync(
        Guid visitId, Guid authorUserId, CancellationToken ct = default)
    {
        var list = store.Responses
            .Where(x => x.VisitId == visitId && x.AuthorUserId == authorUserId)
            .ToList();
        foreach (var r in list)
            r.Answers = store.FormAnswers.Where(a => a.ResponseId == r.Id).ToList();
        return Task.FromResult(list);
    }

    public Task<List<FormResponse>> ListPeerResponsesAsync(
        Guid patientId, Guid excludeAuthorUserId, Guid? visitId, CancellationToken ct = default)
    {
        var q = store.Responses.Where(x =>
            x.PatientId == patientId
            && x.AuthorUserId != null
            && x.AuthorUserId != excludeAuthorUserId);
        if (visitId is Guid vid)
            q = q.Where(x => x.VisitId == vid);
        var list = q.OrderByDescending(x => x.UpdatedAt).ToList();
        foreach (var r in list)
        {
            r.Answers = store.FormAnswers.Where(a => a.ResponseId == r.Id).ToList();
            r.Form = store.Forms.FirstOrDefault(f => f.Id == r.FormId)!;
            if (r.Form is not null) AttachStructure(r.Form);
        }
        return Task.FromResult(list);
    }

    public Task AddResponseAsync(FormResponse response, CancellationToken ct = default)
    {
        store.Responses.Add(response);
        return Task.CompletedTask;
    }

    public Task AddAnswerAsync(FormAnswer answer, CancellationToken ct = default)
    {
        if (!store.FormAnswers.Contains(answer))
            store.FormAnswers.Add(answer);
        var response = store.Responses.FirstOrDefault(r => r.Id == answer.ResponseId);
        if (response is not null && !response.Answers.Contains(answer))
            response.Answers.Add(answer);
        return Task.CompletedTask;
    }

    public void RemoveAnswers(IEnumerable<FormAnswer> answers)
    {
        foreach (var answer in answers)
        {
            store.FormAnswers.Remove(answer);
            foreach (var response in store.Responses)
                response.Answers.Remove(answer);
        }
    }

    public Task<PatientConceptValue?> GetConceptAsync(
        Guid patientId, string system, string conceptKey, CancellationToken ct = default)
        => Task.FromResult(store.PatientConcepts.FirstOrDefault(
            x => x.PatientId == patientId && x.System == system && x.ConceptKey == conceptKey));

    public Task<List<PatientConceptValue>> ListConceptsAsync(Guid patientId, CancellationToken ct = default)
        => Task.FromResult(store.PatientConcepts.Where(x => x.PatientId == patientId).ToList());

    public Task AddConceptAsync(PatientConceptValue value, CancellationToken ct = default)
    {
        store.PatientConcepts.Add(value);
        return Task.CompletedTask;
    }
}

public sealed class FakeEvidenceRepository(InMemoryStore store) : IEvidenceRepository
{
    public Task AddDocumentGroupAsync(IntakeDocumentGroup group, CancellationToken ct = default)
    {
        store.DocumentGroups.Add(group);
        return Task.CompletedTask;
    }

    public Task<IntakeDocumentGroup?> GetDocumentGroupAsync(Guid groupId, CancellationToken ct = default)
    {
        var group = store.DocumentGroups.FirstOrDefault(x => x.Id == groupId);
        if (group is not null)
            group.Files = store.DocumentFiles.Where(f => f.GroupId == group.Id).ToList();
        return Task.FromResult(group);
    }

    public void RemoveDocumentGroup(IntakeDocumentGroup group)
    {
        store.DocumentGroups.Remove(group);
        foreach (var file in store.DocumentFiles.Where(f => f.GroupId == group.Id).ToList())
            store.DocumentFiles.Remove(file);
    }

    public Task<IntakeDocumentFile?> GetDocumentFileAsync(Guid fileId, CancellationToken ct = default)
    {
        var file = store.DocumentFiles.FirstOrDefault(x => x.Id == fileId);
        if (file is not null)
            file.Group = store.DocumentGroups.First(g => g.Id == file.GroupId);
        return Task.FromResult(file);
    }

    public void RemoveDocumentFile(IntakeDocumentFile file) => store.DocumentFiles.Remove(file);

    public void RemovePhoto(PatientPhoto photo) => store.Photos.Remove(photo);

    public Task<int> CountGroupsAsync(Guid patientId, CancellationToken ct = default)
        => Task.FromResult(store.DocumentGroups.Count(x => x.PatientId == patientId));

    public Task AddPhotoAsync(PatientPhoto photo, CancellationToken ct = default)
    {
        store.Photos.Add(photo);
        return Task.CompletedTask;
    }

    public Task AddGpsAsync(GpsPoint point, CancellationToken ct = default)
    {
        store.GpsPoints.Add(point);
        return Task.CompletedTask;
    }

    public Task AddFraudSessionAsync(FraudCaptureSession session, CancellationToken ct = default)
    {
        store.FraudSessions.Add(session);
        return Task.CompletedTask;
    }

    public Task<FraudCaptureSession?> GetFraudSessionAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(store.FraudSessions.FirstOrDefault(x => x.Id == id));

    public Task<FraudCaptureSession?> GetOpenFraudSessionAsync(Guid patientId, Guid userId, CancellationToken ct = default)
        => Task.FromResult(
            store.FraudSessions
                .Where(x => x.PatientId == patientId && x.UserId == userId && x.EndedAt == null)
                .OrderByDescending(x => x.StartedAt)
                .FirstOrDefault());

    public Task AddEvidencePackageAsync(EvidencePackage package, CancellationToken ct = default)
    {
        store.EvidencePackages.Add(package);
        return Task.CompletedTask;
    }

    public Task<EvidencePackage?> GetEvidencePackageAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(store.EvidencePackages.FirstOrDefault(x => x.Id == id));

    public Task<List<FraudCaptureSession>> ListFraudSessionsAsync(FraudReviewStatus? status, int take, CancellationToken ct = default)
    {
        var q = store.FraudSessions.AsEnumerable();
        if (status.HasValue)
            q = q.Where(x => x.ReviewStatus == status);
        return Task.FromResult(q.OrderByDescending(x => x.StartedAt).Take(take).ToList());
    }

    public Task<List<GpsPoint>> ListGpsByPatientAsync(Guid patientId, int take, CancellationToken ct = default)
        => Task.FromResult(store.GpsPoints.Where(x => x.PatientId == patientId).OrderByDescending(x => x.CapturedAt).Take(take).ToList());

    public Task<List<IntakeDocumentGroup>> ListDocumentGroupsByPatientAsync(Guid patientId, CancellationToken ct = default)
    {
        var groups = store.DocumentGroups
            .Where(x => x.PatientId == patientId)
            .OrderByDescending(x => x.UploadedAt)
            .ToList();
        foreach (var g in groups)
            g.Files = store.DocumentFiles.Where(f => f.GroupId == g.Id && f.DeletedAt == null).ToList();
        return Task.FromResult(groups);
    }

    public Task<List<(Guid Id, Guid PatientId, string DocumentType, string TypeLabelFa, int FileCount)>>
        ListDocumentGroupSummariesByPatientAsync(Guid patientId, CancellationToken ct = default)
    {
        var rows = store.DocumentGroups
            .Where(x => x.PatientId == patientId)
            .OrderByDescending(x => x.UploadedAt)
            .Select(g => (
                g.Id,
                g.PatientId,
                g.DocumentType,
                g.TypeLabelFa,
                store.DocumentFiles.Count(f => f.GroupId == g.Id && f.DeletedAt == null)))
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<List<PatientPhoto>> ListPhotosByPatientAsync(Guid patientId, CancellationToken ct = default)
        => Task.FromResult(store.Photos.Where(x => x.PatientId == patientId && x.DeletedAt == null).OrderByDescending(x => x.CapturedAt).ToList());

    public Task<List<PatientPhoto>> ListPhotosBySessionAsync(Guid sessionId, CancellationToken ct = default)
        => Task.FromResult(store.Photos.Where(x => x.SessionId == sessionId && x.DeletedAt == null).OrderBy(x => x.CapturedAt).ToList());

    public Task<PatientPhoto?> GetLatestPortraitAsync(Guid patientId, CancellationToken ct = default)
        => Task.FromResult(store.Photos
            .Where(x => x.PatientId == patientId && x.Kind == UserPhotoKind.Portrait && x.DeletedAt == null)
            .OrderByDescending(x => x.CapturedAt)
            .FirstOrDefault());

    public Task<PatientPhoto?> GetPhotoAsync(Guid photoId, CancellationToken ct = default)
        => Task.FromResult(store.Photos.FirstOrDefault(x => x.Id == photoId));

    public Task<List<IntakeDocumentFile>> ListDocumentFilesByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken ct = default)
    {
        var list = store.DocumentFiles.Where(x => ids.Contains(x.Id)).ToList();
        foreach (var f in list)
        {
            f.Group = store.DocumentGroups.First(g => g.Id == f.GroupId);
            var patient = store.Patients.FirstOrDefault(p => p.Id == f.Group.PatientId);
            if (patient is not null)
            {
                patient.Person = store.Persons.First(p => p.Id == patient.PersonId);
                f.Group.Patient = patient;
            }
        }
        return Task.FromResult(list);
    }

    public Task<List<PatientPhoto>> ListPhotosByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken ct = default)
    {
        var list = store.Photos.Where(x => ids.Contains(x.Id)).ToList();
        foreach (var ph in list)
        {
            var patient = store.Patients.FirstOrDefault(p => p.Id == ph.PatientId);
            if (patient is not null)
            {
                patient.Person = store.Persons.First(p => p.Id == patient.PersonId);
                ph.Patient = patient;
            }
        }
        return Task.FromResult(list);
    }

    public Task<List<IntakeDocumentFile>> ListVaultDocumentFilesAsync(bool trashOnly, int take, CancellationToken ct = default)
    {
        var q = store.DocumentFiles.AsEnumerable();
        q = trashOnly ? q.Where(x => x.DeletedAt != null) : q.Where(x => x.DeletedAt == null);
        var list = q.OrderByDescending(x => x.CreatedAt).Take(take).ToList();
        foreach (var f in list)
        {
            f.Group = store.DocumentGroups.First(g => g.Id == f.GroupId);
            var patient = store.Patients.FirstOrDefault(p => p.Id == f.Group.PatientId);
            if (patient is not null)
            {
                patient.Person = store.Persons.First(p => p.Id == patient.PersonId);
                f.Group.Patient = patient;
            }
        }
        return Task.FromResult(list);
    }

    public Task<List<PatientPhoto>> ListVaultPhotosAsync(bool trashOnly, int take, CancellationToken ct = default)
    {
        var q = store.Photos.AsEnumerable();
        q = trashOnly ? q.Where(x => x.DeletedAt != null) : q.Where(x => x.DeletedAt == null);
        var list = q.OrderByDescending(x => x.CapturedAt).Take(take).ToList();
        foreach (var ph in list)
        {
            var patient = store.Patients.FirstOrDefault(p => p.Id == ph.PatientId);
            if (patient is not null)
            {
                patient.Person = store.Persons.First(p => p.Id == patient.PersonId);
                ph.Patient = patient;
            }
        }
        return Task.FromResult(list);
    }

    public Task<PatientPhoto?> FindPhotoByStorageKeyAsync(string storageKey, CancellationToken ct = default)
    {
        var key = (storageKey ?? "").Replace('\\', '/').Trim();
        var hit = store.Photos
            .Where(x => x.StorageKey == key || x.StorageKey == storageKey)
            .OrderBy(x => x.Kind == UserPhotoKind.Portrait ? 0 : 1)
            .ThenByDescending(x => x.CapturedAt)
            .FirstOrDefault();
        return Task.FromResult(hit);
    }

    public Task<IntakeDocumentFile?> FindDocumentFileByStorageKeyAsync(string storageKey, CancellationToken ct = default)
        => Task.FromResult(store.DocumentFiles.FirstOrDefault(x => x.StorageKey == storageKey));
}

public sealed class FakePlatformRepository(InMemoryStore store) : IPlatformRepository
{
    public Task<PlatformSettings?> GetSettingsAsync(CancellationToken ct = default)
        => Task.FromResult(store.PlatformSettings.OrderBy(x => x.CreatedAt).FirstOrDefault());

    public Task AddSettingsAsync(PlatformSettings settings, CancellationToken ct = default)
    {
        store.PlatformSettings.Add(settings);
        return Task.CompletedTask;
    }

    public Task AddAuditAsync(PlatformAuditEntry entry, CancellationToken ct = default)
    {
        store.PlatformAudit.Add(entry);
        return Task.CompletedTask;
    }

    public Task<List<PlatformAuditEntry>> ListAuditAsync(int take, CancellationToken ct = default)
        => Task.FromResult(store.PlatformAudit.OrderByDescending(x => x.At).Take(take).ToList());
}

public sealed class FakeSmsCampaignTemplateRepository(InMemoryStore store) : ISmsCampaignTemplateRepository
{
    public Task<SmsCampaignTemplate?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(store.SmsCampaignTemplates.FirstOrDefault(x => x.Id == id));

    public Task<SmsCampaignTemplate?> GetByCodeAsync(string code, CancellationToken ct = default)
        => Task.FromResult(store.SmsCampaignTemplates.FirstOrDefault(x => x.Code == code));

    public Task<List<SmsCampaignTemplate>> ListAsync(bool activeOnly, CancellationToken ct = default)
    {
        var q = store.SmsCampaignTemplates.AsEnumerable();
        if (activeOnly) q = q.Where(x => x.IsActive);
        return Task.FromResult(q.OrderBy(x => x.SortOrder).ThenBy(x => x.Title).ToList());
    }

    public Task AddAsync(SmsCampaignTemplate template, CancellationToken ct = default)
    {
        store.SmsCampaignTemplates.Add(template);
        return Task.CompletedTask;
    }
}

public sealed class FakeReportTemplateRepository(InMemoryStore store) : IReportTemplateRepository
{
    public Task<ReportTemplate?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(store.ReportTemplates.FirstOrDefault(x => x.Id == id));

    public Task<ReportTemplate?> GetByClinicAndCodeAsync(Guid clinicId, string code, int? version = null, CancellationToken ct = default)
    {
        var q = store.ReportTemplates.Where(x => x.ClinicId == clinicId && x.Code == code);
        if (version is int v)
            q = q.Where(x => x.Version == v);
        return Task.FromResult(q.OrderByDescending(x => x.Version).FirstOrDefault());
    }

    public Task<List<ReportTemplate>> ListByClinicAsync(Guid clinicId, bool publishedOnly, CancellationToken ct = default)
    {
        var q = store.ReportTemplates.Where(x => x.ClinicId == clinicId);
        if (publishedOnly)
            q = q.Where(x => x.Status == Nabz.Domain.Enums.ReportTemplateStatus.Published);
        return Task.FromResult(q.OrderBy(x => x.Title).ThenByDescending(x => x.Version).ToList());
    }

    public Task AddAsync(ReportTemplate template, CancellationToken ct = default)
    {
        store.ReportTemplates.Add(template);
        return Task.CompletedTask;
    }
}

public sealed class FakeStaffNoticeRepository(InMemoryStore store) : IStaffNoticeRepository
{
    public Task AddAsync(StaffNotice notice, CancellationToken ct = default)
    {
        store.StaffNotices.Add(notice);
        return Task.CompletedTask;
    }

    public Task<StaffNotice?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(store.StaffNotices.FirstOrDefault(x => x.Id == id));

    public Task<StaffNotice?> FindOpenByKindPatientAsync(string kind, Guid patientId, CancellationToken ct = default)
        => Task.FromResult(store.StaffNotices.FirstOrDefault(
            x => x.Kind == kind && x.PatientId == patientId && !x.Acknowledged));

    public Task<List<StaffNotice>> ListAsync(
        string audienceRole, Guid? clinicId, bool? acknowledged, int take, CancellationToken ct = default)
    {
        var role = audienceRole.Trim();
        var q = store.StaffNotices.AsEnumerable()
            .Where(x => ("," + x.AudienceRoles + ",").Contains("," + role + ",", StringComparison.Ordinal));
        if (clinicId.HasValue)
            q = q.Where(x => x.ClinicId == null || x.ClinicId == clinicId.Value);
        if (acknowledged.HasValue)
            q = q.Where(x => x.Acknowledged == acknowledged.Value);
        return Task.FromResult(q.OrderByDescending(x => x.CreatedAt).Take(take).ToList());
    }
}

public sealed class FakeApiAbuseRepository(InMemoryStore store) : IApiAbuseRepository
{
    public Task AddAsync(ApiAbuseIncident incident, CancellationToken ct = default)
    {
        store.ApiAbuseIncidents.Add(incident);
        return Task.CompletedTask;
    }

    public Task<ApiAbuseIncident?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(store.ApiAbuseIncidents.FirstOrDefault(x => x.Id == id));

    public Task<List<ApiAbuseIncident>> ListAsync(bool? acknowledged, int take, CancellationToken ct = default)
    {
        var q = store.ApiAbuseIncidents.AsEnumerable();
        if (acknowledged.HasValue)
            q = q.Where(x => x.Acknowledged == acknowledged.Value);
        return Task.FromResult(q.OrderByDescending(x => x.CreatedAt).Take(take).ToList());
    }
}

public sealed class FakePatientProfileRevisionRepository(InMemoryStore store) : IPatientProfileRevisionRepository
{
    public Task AddRangeAsync(IEnumerable<PatientProfileRevision> items, CancellationToken ct = default)
    {
        store.ProfileRevisions.AddRange(items);
        return Task.CompletedTask;
    }

    public Task<List<PatientProfileRevision>> ListByPatientAsync(Guid patientId, int take, CancellationToken ct = default)
        => Task.FromResult(store.ProfileRevisions.Where(x => x.PatientId == patientId)
            .OrderByDescending(x => x.At).Take(take).ToList());
}

public sealed class FakeContractDayQuotaRepository(InMemoryStore store) : IContractDayQuotaRepository
{
    public Task<ContractDayQuota?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(store.DayQuotas.FirstOrDefault(x => x.Id == id));

    public Task<ContractDayQuota?> GetByContractDateAsync(Guid contractId, DateOnly date, CancellationToken ct = default)
        => Task.FromResult(store.DayQuotas.FirstOrDefault(x => x.ContractId == contractId && x.Date == date));

    public Task<List<ContractDayQuota>> ListByContractAsync(Guid contractId, CancellationToken ct = default)
        => Task.FromResult(store.DayQuotas.Where(x => x.ContractId == contractId).OrderBy(x => x.Date).ToList());

    public Task AddAsync(ContractDayQuota row, CancellationToken ct = default)
    {
        store.DayQuotas.Add(row);
        return Task.CompletedTask;
    }

    public void Remove(ContractDayQuota row) => store.DayQuotas.Remove(row);
}

public sealed class FakeDayVisitStationRepository(InMemoryStore store) : IDayVisitStationRepository
{
    public Task<DayVisitStation?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var row = store.DayVisitStations.FirstOrDefault(x => x.Id == id);
        if (row is not null)
            row.Patient ??= store.Patients.FirstOrDefault(p => p.Id == row.PatientId);
        return Task.FromResult(row);
    }

    public Task<List<DayVisitStation>> ListByPatientDateAsync(Guid patientId, DateOnly visitDate, CancellationToken ct = default)
        => Task.FromResult(store.DayVisitStations
            .Where(x => x.PatientId == patientId && x.VisitDate == visitDate)
            .OrderBy(x => x.StepOrder).ToList());

    public Task<List<DayVisitStation>> ListQueueAsync(
        Guid clinicId, string roomCode, DateOnly visitDate, CancellationToken ct = default)
    {
        var code = roomCode.Trim();
        var rows = store.DayVisitStations
            .Where(x => x.ClinicId == clinicId && x.VisitDate == visitDate && x.RoomCode == code
                        && x.Status is DayVisitStationStatuses.Waiting or DayVisitStationStatuses.CheckedIn
                            or DayVisitStationStatuses.InProgress)
            .OrderBy(x => x.StepOrder).ThenBy(x => x.CreatedAt)
            .ToList();
        foreach (var r in rows)
            r.Patient ??= store.Patients.FirstOrDefault(p => p.Id == r.PatientId);
        return Task.FromResult(rows);
    }

    public Task AddAsync(DayVisitStation row, CancellationToken ct = default)
    {
        store.DayVisitStations.Add(row);
        return Task.CompletedTask;
    }
}

public sealed class FakePacsStudyRepository(InMemoryStore store) : IPacsStudyRepository
{
    public Task<List<PacsStudy>> ListByPatientAsync(Guid patientId, CancellationToken ct = default)
        => Task.FromResult(store.PacsStudies
            .Where(x => x.PatientId == patientId)
            .OrderByDescending(x => x.StudyDate)
            .ToList());

    public Task<List<PacsStudy>> ListByClinicAsync(Guid clinicId, int take = 100, CancellationToken ct = default)
        => Task.FromResult(store.PacsStudies
            .Where(x => x.ClinicId == clinicId)
            .OrderByDescending(x => x.StudyDate)
            .Take(take)
            .ToList());

    public Task AddAsync(PacsStudy row, CancellationToken ct = default)
    {
        store.PacsStudies.Add(row);
        return Task.CompletedTask;
    }
}

public sealed class FakeCompanionLinkRepository(InMemoryStore store) : ICompanionLinkRepository
{
    private void Hydrate(CompanionLink? row)
    {
        if (row is null) return;
        row.Patient = store.Patients.FirstOrDefault(p => p.Id == row.PatientId) ?? row.Patient;
        if (row.Patient is not null)
            row.Patient.Person = store.Persons.FirstOrDefault(p => p.Id == row.Patient.PersonId) ?? row.Patient.Person;
        row.CompanionUser = store.Users.FirstOrDefault(u => u.Id == row.CompanionUserId) ?? row.CompanionUser;
    }

    public Task<CompanionLink?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var row = store.CompanionLinks.FirstOrDefault(x => x.Id == id);
        Hydrate(row);
        return Task.FromResult(row);
    }

    public Task<CompanionLink?> FindAsync(Guid companionUserId, Guid patientId, CancellationToken ct = default)
    {
        var row = store.CompanionLinks.FirstOrDefault(x =>
            x.CompanionUserId == companionUserId && x.PatientId == patientId);
        Hydrate(row);
        return Task.FromResult(row);
    }

    public Task<List<CompanionLink>> ListByCompanionUserAsync(Guid companionUserId, CancellationToken ct = default)
    {
        var list = store.CompanionLinks
            .Where(x => x.CompanionUserId == companionUserId)
            .OrderByDescending(x => x.CreatedAt)
            .ToList();
        foreach (var row in list) Hydrate(row);
        return Task.FromResult(list);
    }

    public Task AddAsync(CompanionLink row, CancellationToken ct = default)
    {
        store.CompanionLinks.Add(row);
        return Task.CompletedTask;
    }

    public void Remove(CompanionLink row) => store.CompanionLinks.Remove(row);
}