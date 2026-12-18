/*
 File: backend/src/Nabz.Database.EF.Sql/Repositories/Repositories.cs
 Description: پیاده‌سازی Repositoryهای v1 روی NabzDbContext
 Parent Dependencies: I*Repository, NabzDbContext
 */

using Microsoft.EntityFrameworkCore;
using Nabz.Application.Identity;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Domain.Entities;
using Nabz.Domain.Enums;

namespace Nabz.Database.EF.Sql.Repositories;

public sealed class PersonRepository(NabzDbContext db) : IPersonRepository
{
    public Task<Person?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.Persons.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<Person?> GetByNationalIdAsync(string nationalId, CancellationToken ct = default)
        => db.Persons.FirstOrDefaultAsync(x => x.NationalId != null && x.NationalId == nationalId, ct);

    public Task<List<Person>> ListByMobileAsync(string mobile, CancellationToken ct = default)
        => db.Persons.Where(x => x.Mobile == mobile).ToListAsync(ct);

    public async Task AddAsync(Person person, CancellationToken ct = default)
        => await db.Persons.AddAsync(person, ct);
}

public sealed class UserRepository(NabzDbContext db) : IUserRepository
{
    private static IQueryable<User> WithPerson(IQueryable<User> q)
        => q.Include(x => x.Person).Include(x => x.Roles);

    public Task<User?> GetByMobileAsync(string mobile, CancellationToken ct = default)
        => WithPerson(db.Users).FirstOrDefaultAsync(x => x.Person.Mobile == mobile, ct);

    public Task<List<User>> ListByMobileAsync(string mobile, CancellationToken ct = default)
        => WithPerson(db.Users).Where(x => x.Person.Mobile == mobile).ToListAsync(ct);

    public Task<User?> GetByNationalIdAsync(string nationalId, CancellationToken ct = default)
        => WithPerson(db.Users)
            .FirstOrDefaultAsync(x => x.Person.NationalId != null && x.Person.NationalId == nationalId, ct);

    public Task<User?> GetByPersonIdAsync(Guid personId, CancellationToken ct = default)
        => WithPerson(db.Users).FirstOrDefaultAsync(x => x.PersonId == personId, ct);

    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => WithPerson(db.Users).FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task AddAsync(User user, CancellationToken ct = default) => await db.Users.AddAsync(user, ct);

    public Task<List<UserRoleAssignment>> ListRolesAsync(Guid userId, CancellationToken ct = default)
        => db.UserRoleAssignments.Where(x => x.UserId == userId).ToListAsync(ct);

    public void AddRole(UserRoleAssignment assignment) => db.UserRoleAssignments.Add(assignment);

    public Task<List<User>> ListUsersAsync(AppRole? excludeHavingRole = null, int take = 500, string? q = null, CancellationToken ct = default)
    {
        // ادمین کلینیک نباید کاربران دارای نقش Platform را اصلاً ببیند
        IQueryable<User> query = ApplyUserSearch(WithPerson(db.Users), excludeHavingRole, q);
        return query.OrderBy(u => u.Person.LastName).ThenBy(u => u.Person.FirstName).Take(take).ToListAsync(ct);
    }

    public async Task<(List<User> Items, int TotalCount)> ListUsersPagedAsync(
        AppRole? excludeHavingRole, int skip, int take, string? q, CancellationToken ct = default)
    {
        IQueryable<User> query = ApplyUserSearch(WithPerson(db.Users), excludeHavingRole, q);
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(u => u.Person.LastName).ThenBy(u => u.Person.FirstName)
            .Skip(skip).Take(take)
            .ToListAsync(ct);
        return (items, total);
    }

    private static IQueryable<User> ApplyUserSearch(
        IQueryable<User> query, AppRole? excludeHavingRole, string? q)
    {
        if (excludeHavingRole is AppRole excluded)
            query = query.Where(u => !u.Roles.Any(r => r.Role == excluded));
        if (string.IsNullOrWhiteSpace(q)) return query;
        var term = q.Trim();
        return query.Where(u =>
            u.Person.FirstName.Contains(term)
            || u.Person.LastName.Contains(term)
            || (u.Person.FirstName + " " + u.Person.LastName).Contains(term)
            || u.Person.Mobile.Contains(term)
            || (u.Person.NationalId != null && u.Person.NationalId.Contains(term)));
    }
}

public sealed class AuthRepository(NabzDbContext db) : IAuthRepository
{
    public async Task AddOtpAsync(OtpChallenge challenge, CancellationToken ct = default)
        => await db.OtpChallenges.AddAsync(challenge, ct);

    public Task<OtpChallenge?> GetLatestActiveOtpAsync(string mobile, string purpose, CancellationToken ct = default)
        => db.OtpChallenges
            .Where(x => x.Mobile == mobile && x.Purpose == purpose && !x.Consumed && x.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(ct);

    public async Task AddSessionAsync(AuthSession session, CancellationToken ct = default)
        => await db.AuthSessions.AddAsync(session, ct);

    public Task<AuthSession?> GetSessionByIdAsync(Guid id, CancellationToken ct = default)
        => db.AuthSessions.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<AuthSession?> GetActiveSessionByTokenHashAsync(string tokenHash, CancellationToken ct = default)
        => db.AuthSessions.FirstOrDefaultAsync(
            x => x.TokenHash == tokenHash && x.RevokedAt == null, ct);

    public Task<List<AuthSession>> ListActiveSessionsAsync(Guid userId, CancellationToken ct = default)
        => db.AuthSessions.Where(x => x.UserId == userId && x.RevokedAt == null).ToListAsync(ct);

    public async Task AddMultiSessionAlertAsync(MultiSessionAlert alert, CancellationToken ct = default)
        => await db.MultiSessionAlerts.AddAsync(alert, ct);

    public Task<MultiSessionAlert?> GetMultiSessionAlertAsync(Guid id, CancellationToken ct = default)
        => db.MultiSessionAlerts.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<List<MultiSessionAlert>> ListMultiSessionAlertsAsync(FraudReviewStatus? status, int take, CancellationToken ct = default)
    {
        var q = db.MultiSessionAlerts.AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ReviewStatus == status);
        return q.OrderByDescending(x => x.CreatedAt).Take(take).ToListAsync(ct);
    }
}

public sealed class ClinicRepository(NabzDbContext db) : IClinicRepository
{
    public Task<Clinic?> GetCurrentAsync(CancellationToken ct = default)
        => db.Clinics.FirstOrDefaultAsync(x => x.IsCurrentTenant, ct);

    public Task<Clinic?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.Clinics.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task AddAsync(Clinic clinic, CancellationToken ct = default) => await db.Clinics.AddAsync(clinic, ct);
}

public sealed class ClinicStationRepository(NabzDbContext db) : IClinicStationRepository
{
    public Task<List<ClinicStation>> ListByClinicAsync(Guid clinicId, bool activeOnly, CancellationToken ct = default)
    {
        var q = db.ClinicStations.Where(x => x.ClinicId == clinicId);
        if (activeOnly) q = q.Where(x => x.IsActive);
        return q.OrderBy(x => x.SortOrder).ThenBy(x => x.TitleFa).ToListAsync(ct);
    }

    public Task<ClinicStation?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.ClinicStations.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<ClinicStation?> GetByClinicAndCodeAsync(Guid clinicId, string code, CancellationToken ct = default)
        => db.ClinicStations.FirstOrDefaultAsync(x => x.ClinicId == clinicId && x.Code == code, ct);

    public async Task AddAsync(ClinicStation station, CancellationToken ct = default)
        => await db.ClinicStations.AddAsync(station, ct);

    public async Task<int> SyncPathwayStationTitlesAsync(string roomCode, string titleFa, CancellationToken ct = default)
    {
        var rows = await db.PathwayStationDefs
            .Where(x => x.RoomCode == roomCode)
            .ToListAsync(ct);
        foreach (var row in rows)
        {
            row.TitleFa = titleFa;
            row.UpdatedAt = DateTime.UtcNow;
        }
        return rows.Count;
    }
}

public sealed class HisInsuranceRepository(NabzDbContext db) : IHisInsuranceRepository
{
    public Task<List<HisInsurance>> ListByClinicAsync(Guid clinicId, bool activeOnly, CancellationToken ct = default)
    {
        var q = db.HisInsurances.Where(x => x.ClinicId == clinicId);
        if (activeOnly) q = q.Where(x => x.IsActive);
        return q.OrderBy(x => x.Title).ThenBy(x => x.ExternalId).ToListAsync(ct);
    }

    public Task<HisInsurance?> GetByClinicAndExternalIdAsync(Guid clinicId, string externalId, CancellationToken ct = default)
        => db.HisInsurances.FirstOrDefaultAsync(x => x.ClinicId == clinicId && x.ExternalId == externalId, ct);

    public async Task AddAsync(HisInsurance row, CancellationToken ct = default)
        => await db.HisInsurances.AddAsync(row, ct);
}

public sealed class HisExternalValueMapRepository(NabzDbContext db) : IHisExternalValueMapRepository
{
    public async Task<HisExternalValueMap?> FindAsync(
        Guid clinicId, string domainKey, string externalValue, CancellationToken ct = default)
    {
        var key = domainKey.Trim().ToLowerInvariant();
        // مرز persistence هم کانونیکال — ردیف قدیمی با ي/ارقام فارسی miss نشود
        var ext = PersianTextNormalizer.NormalizeForHisMapKey(externalValue);
        if (ext.Length == 0) return null;
        var exact = await db.HisExternalValueMaps.FirstOrDefaultAsync(
            x => x.ClinicId == clinicId && x.DomainKey == key && x.ExternalValue == ext, ct);
        if (exact is not null) return exact;
        var lower = ext.ToLowerInvariant();
        return await db.HisExternalValueMaps.FirstOrDefaultAsync(
            x => x.ClinicId == clinicId && x.DomainKey == key && x.ExternalValue.ToLower() == lower, ct);
    }

    public async Task AddAsync(HisExternalValueMap row, CancellationToken ct = default)
    {
        row.DomainKey = row.DomainKey.Trim().ToLowerInvariant();
        row.ExternalValue = PersianTextNormalizer.NormalizeForHisMapKey(row.ExternalValue);
        row.NabzValue = row.NabzValue.Trim();
        await db.HisExternalValueMaps.AddAsync(row, ct);
    }
}

public sealed class HisPatientStagingRepository(NabzDbContext db) : IHisPatientStagingRepository
{
    public Task<HisPatientStaging?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.HisPatientStagings.Include(x => x.MatchedPerson)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<HisPatientStaging?> GetByClinicAndExternalIdAsync(
        Guid clinicId, string externalId, CancellationToken ct = default)
        => db.HisPatientStagings.Include(x => x.MatchedPerson)
            .FirstOrDefaultAsync(x => x.ClinicId == clinicId && x.ExternalId == externalId, ct);

    public Task<List<HisPatientStaging>> ListByClinicAndInsuranceAsync(
        Guid clinicId, string hisInsuranceExternalId, CancellationToken ct = default)
    {
        var ext = hisInsuranceExternalId.Trim();
        return db.HisPatientStagings
            .Include(x => x.MatchedPerson)
            .Where(x => x.ClinicId == clinicId && x.HisInsuranceExternalId == ext)
            .OrderBy(x => x.LastName).ThenBy(x => x.FirstName)
            .ToListAsync(ct);
    }

    public async Task AddAsync(HisPatientStaging row, CancellationToken ct = default)
        => await db.HisPatientStagings.AddAsync(row, ct);
}

public sealed class HisReceptionRepository(NabzDbContext db) : IHisReceptionRepository
{
    public Task<HisReception?> GetByClinicInsuranceReceptionAsync(
        Guid clinicId, string hisInsuranceExternalId, string externalReceptionId, CancellationToken ct = default)
    {
        var ins = hisInsuranceExternalId.Trim();
        var rid = externalReceptionId.Trim();
        return db.HisReceptions.FirstOrDefaultAsync(
            x => x.ClinicId == clinicId
                 && x.HisInsuranceExternalId == ins
                 && x.ExternalReceptionId == rid, ct);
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
        var q = db.HisReceptions.AsQueryable()
            .Where(x => x.ClinicId == clinicId && x.HisInsuranceExternalId == ins);
        if (!includeCancelled)
            q = q.Where(x => !x.IsCancelled);
        if (from is not null)
            q = q.Where(x => x.ReceptionDate == null || x.ReceptionDate >= from);
        if (to is not null)
            q = q.Where(x => x.ReceptionDate == null || x.ReceptionDate <= to);
        if (!string.IsNullOrWhiteSpace(nationalId))
        {
            var nid = nationalId.Trim();
            q = q.Where(x => x.NationalId == nid);
        }

        return q.OrderByDescending(x => x.ReceptionDate)
            .ThenByDescending(x => x.ExternalReceptionId)
            .ToListAsync(ct);
    }

    public Task<List<HisReception>> ListByClinicPersonAsync(
        Guid clinicId,
        Guid personId,
        DateOnly? from,
        DateOnly? to,
        bool includeCancelled,
        CancellationToken ct = default)
    {
        var q = db.HisReceptions.AsQueryable()
            .Where(x => x.ClinicId == clinicId && x.PersonId == personId);
        if (!includeCancelled)
            q = q.Where(x => !x.IsCancelled);
        if (from is not null)
            q = q.Where(x => x.ReceptionDate == null || x.ReceptionDate >= from);
        if (to is not null)
            q = q.Where(x => x.ReceptionDate == null || x.ReceptionDate <= to);

        return q.OrderByDescending(x => x.ReceptionDate)
            .ThenByDescending(x => x.ExternalReceptionId)
            .ToListAsync(ct);
    }

    public async Task AddAsync(HisReception row, CancellationToken ct = default)
        => await db.HisReceptions.AddAsync(row, ct);
}

public sealed class HisCatalogRepository(NabzDbContext db) : IHisCatalogRepository
{
    public Task<HisCatalogItem?> GetByClinicKindExternalAsync(
        Guid clinicId, string kind, string externalId, CancellationToken ct = default)
    {
        var k = kind.Trim();
        var ext = externalId.Trim();
        return db.HisCatalogItems.FirstOrDefaultAsync(
            x => x.ClinicId == clinicId && x.Kind == k && x.ExternalId == ext, ct);
    }

    public Task<List<HisCatalogItem>> ListByClinicAsync(
        Guid clinicId, string? kind, bool activeOnly, CancellationToken ct = default)
    {
        var q = db.HisCatalogItems.AsQueryable().Where(x => x.ClinicId == clinicId);
        if (!string.IsNullOrWhiteSpace(kind))
        {
            var k = kind.Trim();
            q = q.Where(x => x.Kind == k);
        }
        if (activeOnly)
            q = q.Where(x => x.IsActive);
        return q.OrderBy(x => x.Kind).ThenBy(x => x.Title).ToListAsync(ct);
    }

    public async Task AddAsync(HisCatalogItem row, CancellationToken ct = default)
        => await db.HisCatalogItems.AddAsync(row, ct);
}

public sealed class HisReceptionResultRepository(NabzDbContext db) : IHisReceptionResultRepository
{
    public Task<HisReceptionResult?> GetByClinicReceptionLineAsync(
        Guid clinicId, string externalReceptionId, string externalLineId, CancellationToken ct = default)
    {
        var rid = externalReceptionId.Trim();
        var lid = externalLineId.Trim();
        return db.HisReceptionResults.FirstOrDefaultAsync(
            x => x.ClinicId == clinicId && x.ExternalReceptionId == rid && x.ExternalLineId == lid, ct);
    }

    public Task<List<HisReceptionResult>> ListByClinicReceptionAsync(
        Guid clinicId, string externalReceptionId, CancellationToken ct = default)
    {
        var rid = externalReceptionId.Trim();
        return db.HisReceptionResults.AsQueryable()
            .Where(x => x.ClinicId == clinicId && x.ExternalReceptionId == rid)
            .OrderBy(x => x.Title)
            .ToListAsync(ct);
    }

    public Task<List<HisReceptionResult>> ListByClinicReceptionIdsAsync(
        Guid clinicId, IReadOnlyList<string> externalReceptionIds, CancellationToken ct = default)
    {
        var ids = externalReceptionIds.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct().ToList();
        if (ids.Count == 0) return Task.FromResult(new List<HisReceptionResult>());
        return db.HisReceptionResults.AsQueryable()
            .Where(x => x.ClinicId == clinicId && ids.Contains(x.ExternalReceptionId))
            .OrderByDescending(x => x.ExternalReceptionId)
            .ThenBy(x => x.Title)
            .ToListAsync(ct);
    }

    public async Task AddAsync(HisReceptionResult row, CancellationToken ct = default)
        => await db.HisReceptionResults.AddAsync(row, ct);
}

public sealed class PacsStudyRepository(NabzDbContext db) : IPacsStudyRepository
{
    public Task<List<PacsStudy>> ListByPatientAsync(Guid patientId, CancellationToken ct = default)
        => db.PacsStudies.AsQueryable()
            .Where(x => x.PatientId == patientId)
            .OrderByDescending(x => x.StudyDate)
            .ThenBy(x => x.TitleFa)
            .ToListAsync(ct);

    public Task<List<PacsStudy>> ListByClinicAsync(Guid clinicId, int take = 100, CancellationToken ct = default)
        => db.PacsStudies.AsQueryable()
            .Where(x => x.ClinicId == clinicId)
            .OrderByDescending(x => x.StudyDate)
            .ThenBy(x => x.TitleFa)
            .Take(take)
            .ToListAsync(ct);

    public async Task AddAsync(PacsStudy row, CancellationToken ct = default)
        => await db.PacsStudies.AddAsync(row, ct);
}

public sealed class ContractRepository(NabzDbContext db) : IContractRepository
{
    public Task<CorporateContract?> GetByIdAsync(Guid id, bool includeMembers = false, CancellationToken ct = default)
    {
        IQueryable<CorporateContract> q = db.CorporateContracts
            .Include(x => x.Supervisor)!.ThenInclude(s => s!.Person)
            .Include(x => x.PathwayRules);
        if (includeMembers) q = q.Include(x => x.Members).ThenInclude(m => m.Person);
        return q.FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public Task<List<CorporateContract>> ListByClinicAsync(Guid clinicId, CancellationToken ct = default)
        => db.CorporateContracts
            .Include(x => x.Supervisor)!.ThenInclude(s => s!.Person)
            .Include(x => x.PathwayRules)
            // Members را Include نمی‌کنیم — فقط count جداگانه برای لیست سبک
            .Where(x => x.ClinicId == clinicId).ToListAsync(ct);

    public Task<CorporateContract?> FindActiveByHisInsuranceExternalIdAsync(
        Guid clinicId, string hisInsuranceExternalId, Guid? excludeContractId = null, CancellationToken ct = default)
    {
        var ext = hisInsuranceExternalId.Trim();
        var q = db.CorporateContracts.Where(x =>
            x.ClinicId == clinicId
            && x.Status == ContractStatus.Active
            && x.HisInsuranceExternalId == ext);
        if (excludeContractId is Guid ex)
            q = q.Where(x => x.Id != ex);
        return q.FirstOrDefaultAsync(ct);
    }

    public async Task<Dictionary<Guid, int>> CountMembersByContractIdsAsync(
        IReadOnlyList<Guid> contractIds, CancellationToken ct = default)
    {
        if (contractIds.Count == 0) return new Dictionary<Guid, int>();
        var rows = await db.ContractMembers.AsNoTracking()
            .Where(m => contractIds.Contains(m.ContractId))
            .GroupBy(m => m.ContractId)
            .Select(g => new { ContractId = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        return rows.ToDictionary(x => x.ContractId, x => x.Count);
    }

    public async Task<(List<ContractMember> Items, int TotalCount)> ListMembersPagedAsync(
        Guid contractId, int skip, int take, string? q, CancellationToken ct = default)
    {
        var query = db.ContractMembers.AsNoTracking()
            .Include(m => m.Person)
            .Where(m => m.ContractId == contractId);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(m =>
                m.Person.FirstName.Contains(term)
                || m.Person.LastName.Contains(term)
                || (m.Person.NationalId != null && m.Person.NationalId.Contains(term))
                || m.Person.Mobile.Contains(term)
                || (m.PersonnelCode != null && m.PersonnelCode.Contains(term))
                || (m.Department != null && m.Department.Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(m => m.Person.LastName).ThenBy(m => m.Person.FirstName)
            .Skip(skip).Take(take)
            .ToListAsync(ct);
        return (items, total);
    }

    public async Task AddAsync(CorporateContract contract, CancellationToken ct = default)
        => await db.CorporateContracts.AddAsync(contract, ct);

    public Task<ContractMember?> GetMemberByIdAsync(Guid memberId, CancellationToken ct = default)
        => db.ContractMembers.Include(x => x.Person).FirstOrDefaultAsync(x => x.Id == memberId, ct);

    public Task<ContractMember?> FindActiveMemberByNationalIdAsync(Guid clinicId, string nationalId, CancellationToken ct = default)
    {
        // فراخوان باید NID را Normalize کرده باشد؛ مقایسه روی Person
        return db.ContractMembers
            .Include(m => m.Contract)
            .Include(m => m.Person)
            .Where(m => m.Person.NationalId == nationalId
                        && m.Contract.ClinicId == clinicId
                        && m.Contract.Status == ContractStatus.Active)
            .OrderByDescending(m => m.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    public Task<List<ContractMember>> ListActiveMembersByPhoneAsync(Guid clinicId, string mobile, CancellationToken ct = default)
    {
        // موبایل فعلی Person یا شمارهٔ معرفی رستر
        return db.ContractMembers
            .Include(m => m.Contract)
            .Include(m => m.Person)
            .Where(m => m.Contract.ClinicId == clinicId
                        && m.Contract.Status == ContractStatus.Active
                        && (m.Person.Mobile == mobile || m.IntroducedMobile == mobile))
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<List<ContractMembershipLink>> ListMembershipSummariesByNationalIdsAsync(
        IReadOnlyList<string> nationalIds, Guid? clinicIdFilter, bool includeInactive = false, CancellationToken ct = default)
    {
        if (nationalIds.Count == 0) return [];
        var set = nationalIds.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
        if (set.Count == 0) return [];

        var q = db.ContractMembers.AsNoTracking()
            .Where(m => m.Person.NationalId != null && set.Contains(m.Person.NationalId));
        if (clinicIdFilter is Guid clinicId)
            q = q.Where(m => m.Contract.ClinicId == clinicId);
        if (!includeInactive)
            q = q.Where(m => m.Contract.Status == ContractStatus.Active);

        return await q
            .Select(m => new ContractMembershipLink(
                m.Person.NationalId!, m.ContractId, m.Contract.Title, m.Contract.ClinicId, m.Contract.Status.ToString()))
            .ToListAsync(ct);
    }

    public async Task<List<ContractTitleLink>> ListContractTitlesByIdsAsync(
        IReadOnlyList<Guid> contractIds, Guid? clinicIdFilter, bool includeInactive = false, CancellationToken ct = default)
    {
        if (contractIds.Count == 0) return [];
        var set = contractIds.Distinct().ToList();
        var q = db.CorporateContracts.AsNoTracking().Where(c => set.Contains(c.Id));
        if (clinicIdFilter is Guid clinicId)
            q = q.Where(c => c.ClinicId == clinicId);
        if (!includeInactive)
            q = q.Where(c => c.Status == ContractStatus.Active);

        return await q
            .Select(c => new ContractTitleLink(c.Id, c.Title, c.ClinicId, c.Status.ToString()))
            .ToListAsync(ct);
    }

    public Task<ContractMember?> GetMemberByInviteTokenAsync(string token, CancellationToken ct = default)
        => db.ContractMembers.Include(x => x.Person).FirstOrDefaultAsync(x => x.InviteToken == token, ct);

    public async Task AddMemberAsync(ContractMember member, CancellationToken ct = default)
        => await db.ContractMembers.AddAsync(member, ct);

    public void RemoveMember(ContractMember member)
        => db.ContractMembers.Remove(member);

    public async Task AddSmsLogAsync(ContractSmsLog log, CancellationToken ct = default)
        => await db.ContractSmsLogs.AddAsync(log, ct);

    public Task<ContractSupervisor?> GetSupervisorByPhoneAsync(string phone, CancellationToken ct = default)
        => db.ContractSupervisors.Include(x => x.Contract).Include(x => x.Person)
            .FirstOrDefaultAsync(x => x.Person.Mobile == phone && x.IsActive, ct);

    public void RemovePathwayRules(IEnumerable<ContractPathwayRule> rules)
        => db.ContractPathwayRules.RemoveRange(rules);

    public Task<ContractPathwayRule?> GetPathwayRuleByIdAsync(Guid ruleId, CancellationToken ct = default)
        => db.ContractPathwayRules.FirstOrDefaultAsync(x => x.Id == ruleId, ct);

    public Task<List<ContractPathwayRule>> ListPathwayRulesByLibraryPathwayIdAsync(Guid libraryPathwayId, CancellationToken ct = default)
        => db.ContractPathwayRules.Where(x => x.LibraryPathwayId == libraryPathwayId).ToListAsync(ct);

    public async Task AddPathwayRuleAsync(ContractPathwayRule rule, CancellationToken ct = default)
        => await db.ContractPathwayRules.AddAsync(rule, ct);
}

public sealed class PathwayCatalogRepository(NabzDbContext db) : IPathwayCatalogRepository
{
    private static IQueryable<PathwayDefinition> WithStations(IQueryable<PathwayDefinition> q, bool includeStations)
        => includeStations ? q.Include(x => x.Stations) : q;

    public Task<PathwayDefinition?> GetByIdAsync(Guid id, bool includeStations = true, CancellationToken ct = default)
        => WithStations(db.PathwayDefinitions.AsQueryable(), includeStations)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<PathwayDefinition?> GetByCodeAsync(string code, bool includeStations = true, CancellationToken ct = default)
        => WithStations(db.PathwayDefinitions.AsQueryable(), includeStations)
            .FirstOrDefaultAsync(x => x.Code == code, ct);

    public Task<PathwayStationDef?> GetStationByIdAsync(Guid stationDefId, CancellationToken ct = default)
        => db.PathwayStationDefs.FirstOrDefaultAsync(x => x.Id == stationDefId, ct);

    public Task<List<PathwayDefinition>> ListActiveAsync(CancellationToken ct = default)
        => db.PathwayDefinitions.Include(x => x.Stations)
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .ToListAsync(ct);

    public Task<List<PathwayDefinition>> ListAsync(string? query, bool libraryOnly, int take, CancellationToken ct = default)
    {
        var q = db.PathwayDefinitions.Include(x => x.Stations).AsQueryable();
        if (libraryOnly)
            q = q.Where(x => x.IsInLibrary);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var t = query.Trim();
            q = q.Where(x =>
                x.Title.Contains(t) || x.Code.Contains(t)
                || (x.Description != null && x.Description.Contains(t))
                || x.JobCategory.Contains(t) || x.Gender.Contains(t));
        }
        return q.OrderBy(x => x.Code).Take(take).ToListAsync(ct);
    }

    public Task<int> CountAsync(CancellationToken ct = default)
        => db.PathwayDefinitions.CountAsync(ct);

    public async Task AddAsync(PathwayDefinition def, CancellationToken ct = default)
        => await db.PathwayDefinitions.AddAsync(def, ct);

    public void Remove(PathwayDefinition def) => db.PathwayDefinitions.Remove(def);

    public void RemoveRange(IEnumerable<PathwayDefinition> defs)
        => db.PathwayDefinitions.RemoveRange(defs);

    public void RemoveStations(IEnumerable<PathwayStationDef> stations)
        => db.PathwayStationDefs.RemoveRange(stations);

    public Task<int> CountAttachedContractsAsync(Guid pathwayId, CancellationToken ct = default)
        => db.ContractPathwayRules
            .Where(x => x.LibraryPathwayId == pathwayId)
            .Select(x => x.ContractId)
            .Distinct()
            .CountAsync(ct);

    public async Task<(int ActiveMatched, int PreviouslyUsed)> CountMemberUsageAsync(Guid pathwayId, CancellationToken ct = default)
    {
        // match با عنوان مسیر قرارداد متصل به کاتالوگ — هم‌تراز ApplyPathwayRules
        var matched = db.ContractPathwayRules
            .Where(r => r.LibraryPathwayId == pathwayId)
            .Join(
                db.ContractMembers,
                r => new { r.ContractId, Title = r.Title },
                m => new { m.ContractId, Title = m.MatchedPathwayTitle ?? "" },
                (r, m) => m);

        var active = await matched.Where(m => m.OnboardingStage != OnboardingStage.Completed).Select(m => m.Id).Distinct().CountAsync(ct);
        var previously = await matched.Where(m => m.OnboardingStage == OnboardingStage.Completed).Select(m => m.Id).Distinct().CountAsync(ct);
        return (active, previously);
    }

    public Task<List<PatientPathwayStationProgress>> ListProgressByPatientAsync(Guid patientId, CancellationToken ct = default)
        => db.PatientPathwayStationProgresses.Where(x => x.PatientId == patientId).ToListAsync(ct);

    public Task<PatientPathwayStationProgress?> GetProgressAsync(Guid patientId, Guid stationDefId, CancellationToken ct = default)
        => db.PatientPathwayStationProgresses
            .FirstOrDefaultAsync(x => x.PatientId == patientId && x.PathwayStationDefId == stationDefId, ct);

    public async Task AddProgressAsync(PatientPathwayStationProgress progress, CancellationToken ct = default)
        => await db.PatientPathwayStationProgresses.AddAsync(progress, ct);
}

public sealed class PatientRepository(NabzDbContext db) : IPatientRepository
{
    private static IQueryable<Patient> WithPerson(IQueryable<Patient> q)
        => q.Include(x => x.Person);

    public Task<Patient?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => WithPerson(db.Patients).FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<Patient?> GetByNationalIdAsync(string nationalId, Guid clinicId, CancellationToken ct = default)
        => WithPerson(db.Patients)
            .FirstOrDefaultAsync(x => x.ClinicId == clinicId && x.Person.NationalId == nationalId, ct);

    public Task<Patient?> GetByPersonIdAsync(Guid personId, Guid clinicId, CancellationToken ct = default)
        => WithPerson(db.Patients).FirstOrDefaultAsync(x => x.ClinicId == clinicId && x.PersonId == personId, ct);

    public Task<Patient?> GetByOwnerUserIdAsync(Guid userId, CancellationToken ct = default)
        => WithPerson(db.Patients).FirstOrDefaultAsync(x => x.OwnerUserId == userId, ct);

    public Task<Patient?> GetByQrTokenAsync(string qrToken, CancellationToken ct = default)
    {
        var token = (qrToken ?? "").Trim();
        if (token.Length == 0) return Task.FromResult<Patient?>(null);
        return WithPerson(db.Patients).FirstOrDefaultAsync(x => x.QrToken == token, ct);
    }

    public async Task<Dictionary<Guid, Guid>> MapPatientIdsByOwnerUserIdsAsync(
        IReadOnlyList<Guid> userIds, CancellationToken ct = default)
    {
        if (userIds.Count == 0) return new Dictionary<Guid, Guid>();
        var rows = await db.Patients
            .AsNoTracking()
            .Where(x => x.OwnerUserId != null && userIds.Contains(x.OwnerUserId.Value))
            .Select(x => new { OwnerId = x.OwnerUserId!.Value, x.Id })
            .ToListAsync(ct);
        // یک Owner حداکثر یک Patient — در صورت تکرار، اولین را نگه می‌داریم
        return rows.GroupBy(r => r.OwnerId).ToDictionary(g => g.Key, g => g.First().Id);
    }

    public Task<Patient?> GetByPhoneAsync(string phone, Guid clinicId, CancellationToken ct = default)
        => WithPerson(db.Patients)
            .FirstOrDefaultAsync(x => x.ClinicId == clinicId && x.Person.Mobile == phone, ct);

    public Task<List<Patient>> ListByPhoneAsync(string phone, Guid clinicId, CancellationToken ct = default)
        => WithPerson(db.Patients)
            .Where(x => x.ClinicId == clinicId && x.Person.Mobile == phone).ToListAsync(ct);

    public Task<List<Patient>> SearchAsync(Guid clinicId, string? query, int take, CancellationToken ct = default)
    {
        var q = WithPerson(db.Patients).Where(x => x.ClinicId == clinicId);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var t = query.Trim();
            q = q.Where(x => x.Person.FirstName.Contains(t) || x.Person.LastName.Contains(t)
                || (x.Person.FirstName + " " + x.Person.LastName).Contains(t)
                || (x.Person.NationalId != null && x.Person.NationalId.Contains(t))
                || x.Person.Mobile.Contains(t));
        }
        return q.OrderBy(x => x.Person.LastName).ThenBy(x => x.Person.FirstName).Take(take).ToListAsync(ct);
    }

    public async Task AddAsync(Patient patient, CancellationToken ct = default) => await db.Patients.AddAsync(patient, ct);

    public Task<SpecialistChartReadModel?> GetChartReadModelAsync(Guid patientId, CancellationToken ct = default)
        => db.SpecialistChartReadModels.AsNoTracking().FirstOrDefaultAsync(x => x.PatientId == patientId, ct);

    public async Task UpsertChartReadModelAsync(SpecialistChartReadModel row, CancellationToken ct = default)
    {
        var existing = await db.SpecialistChartReadModels.FirstOrDefaultAsync(x => x.PatientId == row.PatientId, ct);
        if (existing is null)
        {
            await db.SpecialistChartReadModels.AddAsync(row, ct);
            return;
        }
        existing.ClinicId = row.ClinicId;
        existing.ChartJson = row.ChartJson;
        existing.BuiltAt = row.BuiltAt;
        existing.SchemaVersion = row.SchemaVersion;
        existing.UpdatedAt = DateTime.UtcNow;
    }

    public async Task DeleteChartReadModelAsync(Guid patientId, CancellationToken ct = default)
    {
        var existing = await db.SpecialistChartReadModels.FirstOrDefaultAsync(x => x.PatientId == patientId, ct);
        if (existing is not null)
            db.SpecialistChartReadModels.Remove(existing);
    }

    public Task<List<Guid>> ListPatientIdsNeedingChartRebuildAsync(int schemaVersion, int take, CancellationToken ct = default)
    {
        var limit = Math.Clamp(take, 1, 200);
        return (
            from p in db.Patients.AsNoTracking()
            join r in db.SpecialistChartReadModels.AsNoTracking() on p.Id equals r.PatientId into gj
            from r in gj.DefaultIfEmpty()
            where r == null || r.SchemaVersion != schemaVersion || r.BuiltAt < p.UpdatedAt
            orderby p.UpdatedAt descending
            select p.Id
        ).Take(limit).ToListAsync(ct);
    }
}

public sealed class PatientProfileRevisionRepository(NabzDbContext db) : IPatientProfileRevisionRepository
{
    public async Task AddRangeAsync(IEnumerable<PatientProfileRevision> items, CancellationToken ct = default)
        => await db.PatientProfileRevisions.AddRangeAsync(items, ct);

    public Task<List<PatientProfileRevision>> ListByPatientAsync(Guid patientId, int take, CancellationToken ct = default)
        => db.PatientProfileRevisions
            .Where(x => x.PatientId == patientId)
            .OrderByDescending(x => x.At)
            .Take(take)
            .ToListAsync(ct);
}

public sealed class FormChannelPointerRepository(NabzDbContext db) : IFormChannelPointerRepository
{
    public async Task<FormChannelPointer?> GetAsync(Guid clinicId, FormKind kind, string code, CancellationToken ct = default)
    {
        // LINQ به SQL موجودیت‌های Added را نمی‌بیند؛ اول Local تا Promote+Ensure در یک Save تکراری نسازند
        var local = db.FormChannelPointers.Local.FirstOrDefault(x =>
            x.ClinicId == clinicId && x.Kind == kind && x.Code == code);
        if (local is not null) return local;
        return await db.FormChannelPointers.FirstOrDefaultAsync(
            x => x.ClinicId == clinicId && x.Kind == kind && x.Code == code, ct);
    }

    public Task<List<FormChannelPointer>> ListByClinicAsync(Guid clinicId, FormKind kind, CancellationToken ct = default)
        => db.FormChannelPointers.Where(x => x.ClinicId == clinicId && x.Kind == kind).ToListAsync(ct);

    public async Task AddAsync(FormChannelPointer pointer, CancellationToken ct = default)
        => await db.FormChannelPointers.AddAsync(pointer, ct);
}

public sealed class FormRepository(NabzDbContext db) : IFormRepository
{
    public Task<FormDefinition?> GetByIdAsync(Guid id, bool includeStructure = true, CancellationToken ct = default)
    {
        IQueryable<FormDefinition> q = db.FormDefinitions;
        if (includeStructure) q = q.Include(x => x.Sections).Include(x => x.Items);
        return q.FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task<FormDefinition?> ResolveByChannelAsync(
        Guid clinicId, FormKind kind, string code, FormChannel channel, bool includeStructure = true, CancellationToken ct = default)
    {
        var ptr = await db.FormChannelPointers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.ClinicId == clinicId && x.Kind == kind && x.Code == code, ct);
        var targetId = channel == FormChannel.Preview ? ptr?.PreviewFormDefinitionId : ptr?.ActiveFormDefinitionId;
        if (targetId is Guid id)
            return await GetByIdAsync(id, includeStructure, ct);

        // fallback seed اولیه قبل از ست pointer: بالاترین Published
        IQueryable<FormDefinition> q = db.FormDefinitions.Where(x =>
            x.ClinicId == clinicId && x.Kind == kind && x.Code == code && x.OwnerUserId == null
            && x.Status == FormPublishStatus.Published);
        if (includeStructure) q = q.Include(x => x.Sections).Include(x => x.Items);
        return await q.OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);
    }

    public async Task<List<FormDefinition>> ListChannelFormsAsync(
        Guid clinicId, FormKind kind, FormChannel channel, bool includeStructure = true, CancellationToken ct = default)
    {
        var ptrs = await db.FormChannelPointers.AsNoTracking()
            .Where(x => x.ClinicId == clinicId && x.Kind == kind)
            .ToListAsync(ct);
        var ids = ptrs
            .Select(p => channel == FormChannel.Preview ? p.PreviewFormDefinitionId : p.ActiveFormDefinitionId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();
        if (ids.Count == 0) return new List<FormDefinition>();

        IQueryable<FormDefinition> q = db.FormDefinitions.Where(x => ids.Contains(x.Id));
        if (includeStructure) q = q.Include(x => x.Sections).Include(x => x.Items);
        return await q.OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToListAsync(ct);
    }

    public async Task<int> GetMaxVersionAsync(Guid clinicId, FormKind kind, string code, CancellationToken ct = default)
    {
        var max = await db.FormDefinitions
            .Where(x => x.ClinicId == clinicId && x.Kind == kind && x.Code == code && x.OwnerUserId == null)
            .Select(x => (int?)x.Version)
            .MaxAsync(ct);
        return max ?? 0;
    }

    public Task<List<FormDefinition>> ListVersionsByCodeAsync(
        Guid clinicId, FormKind kind, string code, bool includeStructure = false, CancellationToken ct = default)
    {
        IQueryable<FormDefinition> q = db.FormDefinitions.Where(x =>
            x.ClinicId == clinicId && x.Kind == kind && x.Code == code && x.OwnerUserId == null);
        if (includeStructure) q = q.Include(x => x.Sections).Include(x => x.Items);
        return q.OrderByDescending(x => x.Version).ToListAsync(ct);
    }

    public Task<List<FormDefinition>> ListByClinicAsync(Guid clinicId, FormKind kind = FormKind.PreAdmit, CancellationToken ct = default)
        => db.FormDefinitions.Where(x => x.ClinicId == clinicId && x.Kind == kind)
            .OrderBy(x => x.SortOrder).ToListAsync(ct);

    public Task<List<FormDefinition>> ListByClinicWithStructureAsync(Guid clinicId, FormKind kind = FormKind.PreAdmit, CancellationToken ct = default)
        => db.FormDefinitions.Include(x => x.Sections).Include(x => x.Items)
            .Where(x => x.ClinicId == clinicId && x.Kind == kind)
            .OrderBy(x => x.SortOrder).ToListAsync(ct);

    public async Task AddAsync(FormDefinition form, CancellationToken ct = default)
        => await db.FormDefinitions.AddAsync(form, ct);

    public Task<FormResponse?> GetResponseAsync(
        Guid patientId, Guid formId, CancellationToken ct = default, bool includeAnswers = true)
    {
        // فقط پاسخ پیش‌پذیرش — بالینی Author/Visit دارد
        IQueryable<FormResponse> q = db.FormResponses;
        if (includeAnswers)
            q = q.Include(x => x.Answers);
        return q.FirstOrDefaultAsync(x => x.PatientId == patientId && x.FormId == formId
                                          && x.AuthorUserId == null && x.VisitId == null, ct);
    }

    public Task<FormResponse?> GetLatestSubmittedPreadmitAsync(
        Guid patientId, string? formCode = null, CancellationToken ct = default, bool includeAnswers = true)
    {
        // پس از Fork/Publish، پاسخ روی FormId قدیمی می‌ماند؛ با Code پیدا می‌شود
        IQueryable<FormResponse> q = db.FormResponses.Include(x => x.Form);
        if (includeAnswers)
            q = q.Include(x => x.Answers);
        q = q.Where(x => x.PatientId == patientId
                         && x.AuthorUserId == null
                         && x.VisitId == null
                         && x.Status == FormResponseStatus.Submitted);
        if (!string.IsNullOrWhiteSpace(formCode))
        {
            var code = formCode.Trim();
            q = q.Where(x => x.FormCode == code || (x.Form != null && x.Form.Code == code));
        }
        return q.OrderByDescending(x => x.SubmittedAt ?? x.UpdatedAt).FirstOrDefaultAsync(ct);
    }

    public async Task AddResponseAsync(FormResponse response, CancellationToken ct = default)
        => await db.FormResponses.AddAsync(response, ct);

    public async Task AddAnswerAsync(FormAnswer answer, CancellationToken ct = default)
        => await db.FormAnswers.AddAsync(answer, ct);

    public void RemoveAnswers(IEnumerable<FormAnswer> answers) => db.FormAnswers.RemoveRange(answers);
}

public sealed class ClinicalFormRepository(NabzDbContext db) : IClinicalFormRepository
{
    public Task<FormDefinition?> GetDefinitionAsync(Guid id, bool includeStructure = true, CancellationToken ct = default)
    {
        IQueryable<FormDefinition> q = db.FormDefinitions.Where(x => x.Kind == FormKind.Clinical);
        if (includeStructure) q = q.Include(x => x.Sections).Include(x => x.Items);
        return q.FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task<FormDefinition?> ResolveByChannelAsync(
        Guid clinicId, string code, FormChannel channel, bool includeStructure = true, CancellationToken ct = default)
    {
        var ptr = await db.FormChannelPointers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.ClinicId == clinicId && x.Kind == FormKind.Clinical && x.Code == code, ct);
        var targetId = channel == FormChannel.Preview ? ptr?.PreviewFormDefinitionId : ptr?.ActiveFormDefinitionId;
        if (targetId is Guid id)
            return await GetDefinitionAsync(id, includeStructure, ct);

        IQueryable<FormDefinition> q = db.FormDefinitions.Where(x =>
            x.ClinicId == clinicId && x.Kind == FormKind.Clinical && x.Code == code && x.OwnerUserId == null
            && x.Status == FormPublishStatus.Published);
        if (includeStructure) q = q.Include(x => x.Sections).Include(x => x.Items);
        return await q.OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);
    }

    public async Task<List<FormDefinition>> ListChannelFormsAsync(
        Guid clinicId, FormChannel channel, bool includeStructure = true, CancellationToken ct = default)
    {
        var ptrs = await db.FormChannelPointers.AsNoTracking()
            .Where(x => x.ClinicId == clinicId && x.Kind == FormKind.Clinical)
            .ToListAsync(ct);
        var ids = ptrs
            .Select(p => channel == FormChannel.Preview ? p.PreviewFormDefinitionId : p.ActiveFormDefinitionId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();
        if (ids.Count == 0) return new List<FormDefinition>();

        IQueryable<FormDefinition> q = db.FormDefinitions.Where(x => ids.Contains(x.Id) && x.Kind == FormKind.Clinical);
        if (includeStructure) q = q.Include(x => x.Sections).Include(x => x.Items);
        return await q.OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToListAsync(ct);
    }

    public async Task<int> GetMaxVersionAsync(Guid clinicId, string code, CancellationToken ct = default)
    {
        var max = await db.FormDefinitions
            .Where(x => x.ClinicId == clinicId && x.Kind == FormKind.Clinical && x.Code == code && x.OwnerUserId == null)
            .Select(x => (int?)x.Version)
            .MaxAsync(ct);
        return max ?? 0;
    }

    public Task<List<FormDefinition>> ListVersionsByCodeAsync(
        Guid clinicId, string code, bool includeStructure = false, CancellationToken ct = default)
    {
        IQueryable<FormDefinition> q = db.FormDefinitions.Where(x =>
            x.ClinicId == clinicId && x.Kind == FormKind.Clinical && x.Code == code && x.OwnerUserId == null);
        if (includeStructure) q = q.Include(x => x.Sections).Include(x => x.Items);
        return q.OrderByDescending(x => x.Version).ToListAsync(ct);
    }

    public Task<List<FormDefinition>> ListClinicalCatalogAsync(
        Guid clinicId, Guid? specialistUserId, bool includePeerDrafts, CancellationToken ct = default)
    {
        IQueryable<FormDefinition> q = db.FormDefinitions
            .Include(x => x.Sections).Include(x => x.Items)
            .Where(x => x.ClinicId == clinicId && x.Kind == FormKind.Clinical);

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
            // ادمین: همهٔ فرم‌های بالینی کلینیک (+اختصاصی پزشکان published)
            q = q.Where(x =>
                x.OwnerScope == FormOwnerScope.Clinic
                || x.Status == FormPublishStatus.Published
                || includePeerDrafts);
        }

        return q.OrderBy(x => x.SortOrder).ThenBy(x => x.Title).ToListAsync(ct);
    }

    public async Task AddDefinitionAsync(FormDefinition form, CancellationToken ct = default)
        => await db.FormDefinitions.AddAsync(form, ct);

    public Task<ClinicalVisit?> GetOpenVisitAsync(Guid clinicId, Guid patientId, CancellationToken ct = default)
        => db.ClinicalVisits.FirstOrDefaultAsync(
            x => x.ClinicId == clinicId && x.PatientId == patientId && x.ClosedAt == null, ct);

    public Task<ClinicalVisit?> GetVisitAsync(Guid visitId, CancellationToken ct = default)
        => db.ClinicalVisits.FirstOrDefaultAsync(x => x.Id == visitId, ct);

    public async Task AddVisitAsync(ClinicalVisit visit, CancellationToken ct = default)
        => await db.ClinicalVisits.AddAsync(visit, ct);

    public Task<List<FormResponse>> ListVisitResponsesAsync(Guid visitId, CancellationToken ct = default)
        // Items+Sections برای گزارش / projector؛ مسیر GET clinical-summaries از فلت می‌خواند
        => db.FormResponses.Include(x => x.Answers)
            .Include(x => x.Form).ThenInclude(f => f!.Items)
            .Include(x => x.Form).ThenInclude(f => f!.Sections)
            .Where(x => x.VisitId == visitId)
            .OrderByDescending(x => x.UpdatedAt)
            .ToListAsync(ct);

    public Task<List<FormResponse>> ListVisitResponseStampsAsync(Guid visitId, CancellationToken ct = default)
        => db.FormResponses.AsNoTracking()
            .Where(x => x.VisitId == visitId)
            .OrderByDescending(x => x.UpdatedAt)
            .ToListAsync(ct);

    public Task<FormResponse?> GetResponseWithChartStructureAsync(Guid responseId, CancellationToken ct = default)
        => db.FormResponses.AsSplitQuery()
            .Include(x => x.Answers)
            .Include(x => x.Form).ThenInclude(f => f!.Items)
            .Include(x => x.Form).ThenInclude(f => f!.Sections)
            .FirstOrDefaultAsync(x => x.Id == responseId, ct);

    public Task<List<ClinicalChartSummaryReadModel>> ListClinicalSummaryReadModelsByVisitAsync(
        Guid visitId, CancellationToken ct = default)
        => db.ClinicalChartSummaryReadModels.AsNoTracking()
            .Where(x => x.VisitId == visitId)
            .ToListAsync(ct);

    public async Task UpsertClinicalSummaryReadModelAsync(
        ClinicalChartSummaryReadModel row, CancellationToken ct = default)
    {
        var existing = await db.ClinicalChartSummaryReadModels
            .FirstOrDefaultAsync(x => x.ResponseId == row.ResponseId, ct);
        if (existing is null)
        {
            await db.ClinicalChartSummaryReadModels.AddAsync(row, ct);
            return;
        }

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

    public Task<List<Guid>> ListResponseIdsNeedingClinicalSummaryRebuildAsync(
        int schemaVersion, int take, CancellationToken ct = default)
    {
        var limit = Math.Clamp(take, 1, 200);
        return (
            from r in db.FormResponses.AsNoTracking()
            where r.VisitId != null
            join s in db.ClinicalChartSummaryReadModels.AsNoTracking() on r.Id equals s.ResponseId into gj
            from s in gj.DefaultIfEmpty()
            where s == null || s.SchemaVersion != schemaVersion || s.SourceUpdatedAt < r.UpdatedAt
            orderby r.UpdatedAt descending
            select r.Id
        ).Take(limit).ToListAsync(ct);
    }

    public Task<List<Guid>> ListResponseIdsByFormIdAsync(Guid formId, CancellationToken ct = default)
        => db.FormResponses.AsNoTracking()
            .Where(x => x.FormId == formId && x.VisitId != null)
            .Select(x => x.Id)
            .ToListAsync(ct);

    public Task<FormResponse?> GetClinicalResponseAsync(
        Guid patientId, Guid formId, Guid authorUserId, Guid visitId, CancellationToken ct = default)
        => db.FormResponses.Include(x => x.Answers)
            .FirstOrDefaultAsync(x =>
                x.PatientId == patientId && x.FormId == formId
                && x.AuthorUserId == authorUserId && x.VisitId == visitId, ct);

    public Task<List<FormResponse>> ListVisitResponsesByAuthorAsync(
        Guid visitId, Guid authorUserId, CancellationToken ct = default)
        => db.FormResponses.Include(x => x.Answers)
            .Where(x => x.VisitId == visitId && x.AuthorUserId == authorUserId)
            .ToListAsync(ct);

    public Task<List<FormResponse>> ListPeerResponsesAsync(
        Guid patientId, Guid excludeAuthorUserId, Guid? visitId, CancellationToken ct = default)
    {
        // Sections+Items تا مسیر peer بدون hit اضافه به GetDefinition هم ساختار داشته باشد
        var q = db.FormResponses.Include(x => x.Answers)
            .Include(x => x.Form).ThenInclude(f => f!.Items)
            .Include(x => x.Form).ThenInclude(f => f!.Sections)
            .Where(x => x.PatientId == patientId
                        && x.AuthorUserId != null
                        && x.AuthorUserId != excludeAuthorUserId);
        if (visitId is Guid vid)
            q = q.Where(x => x.VisitId == vid);
        return q.OrderByDescending(x => x.UpdatedAt).ToListAsync(ct);
    }

    public async Task AddResponseAsync(FormResponse response, CancellationToken ct = default)
        => await db.FormResponses.AddAsync(response, ct);

    public async Task AddAnswerAsync(FormAnswer answer, CancellationToken ct = default)
        => await db.FormAnswers.AddAsync(answer, ct);

    public void RemoveAnswers(IEnumerable<FormAnswer> answers) => db.FormAnswers.RemoveRange(answers);

    public Task<PatientConceptValue?> GetConceptAsync(
        Guid patientId, string system, string conceptKey, CancellationToken ct = default)
        => db.PatientConceptValues.FirstOrDefaultAsync(
            x => x.PatientId == patientId && x.System == system && x.ConceptKey == conceptKey, ct);

    public Task<List<PatientConceptValue>> ListConceptsAsync(Guid patientId, CancellationToken ct = default)
        => db.PatientConceptValues.Where(x => x.PatientId == patientId).ToListAsync(ct);

    public async Task AddConceptAsync(PatientConceptValue value, CancellationToken ct = default)
        => await db.PatientConceptValues.AddAsync(value, ct);
}

public sealed class EvidenceRepository(NabzDbContext db) : IEvidenceRepository
{
    public async Task AddDocumentGroupAsync(IntakeDocumentGroup group, CancellationToken ct = default)
        => await db.IntakeDocumentGroups.AddAsync(group, ct);

    public Task<IntakeDocumentGroup?> GetDocumentGroupAsync(Guid groupId, CancellationToken ct = default)
        => db.IntakeDocumentGroups.Include(x => x.Files).FirstOrDefaultAsync(x => x.Id == groupId, ct);

    public void RemoveDocumentGroup(IntakeDocumentGroup group) => db.IntakeDocumentGroups.Remove(group);

    public Task<IntakeDocumentFile?> GetDocumentFileAsync(Guid fileId, CancellationToken ct = default)
        => db.IntakeDocumentFiles.Include(x => x.Group).FirstOrDefaultAsync(x => x.Id == fileId, ct);

    public void RemoveDocumentFile(IntakeDocumentFile file) => db.IntakeDocumentFiles.Remove(file);

    public void RemovePhoto(PatientPhoto photo) => db.PatientPhotos.Remove(photo);

    public Task<int> CountGroupsAsync(Guid patientId, CancellationToken ct = default)
        => db.IntakeDocumentGroups.CountAsync(x => x.PatientId == patientId, ct);

    public async Task AddPhotoAsync(PatientPhoto photo, CancellationToken ct = default)
        => await db.PatientPhotos.AddAsync(photo, ct);

    public async Task AddGpsAsync(GpsPoint point, CancellationToken ct = default)
        => await db.GpsPoints.AddAsync(point, ct);

    public async Task AddFraudSessionAsync(FraudCaptureSession session, CancellationToken ct = default)
        => await db.FraudCaptureSessions.AddAsync(session, ct);

    public Task<FraudCaptureSession?> GetFraudSessionAsync(Guid id, CancellationToken ct = default)
        => db.FraudCaptureSessions.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<FraudCaptureSession?> GetOpenFraudSessionAsync(Guid patientId, Guid userId, CancellationToken ct = default)
        => db.FraudCaptureSessions
            .Where(x => x.PatientId == patientId && x.UserId == userId && x.EndedAt == null)
            .OrderByDescending(x => x.StartedAt)
            .FirstOrDefaultAsync(ct);

    public async Task AddEvidencePackageAsync(EvidencePackage package, CancellationToken ct = default)
        => await db.EvidencePackages.AddAsync(package, ct);

    public Task<EvidencePackage?> GetEvidencePackageAsync(Guid id, CancellationToken ct = default)
        => db.EvidencePackages.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<List<FraudCaptureSession>> ListFraudSessionsAsync(FraudReviewStatus? status, int take, CancellationToken ct = default)
    {
        var q = db.FraudCaptureSessions.AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ReviewStatus == status);
        return q.OrderByDescending(x => x.StartedAt).Take(take).ToListAsync(ct);
    }

    public Task<List<GpsPoint>> ListGpsByPatientAsync(Guid patientId, int take, CancellationToken ct = default)
        => db.GpsPoints.Where(x => x.PatientId == patientId).OrderByDescending(x => x.CapturedAt).Take(take).ToListAsync(ct);

    public Task<List<IntakeDocumentGroup>> ListDocumentGroupsByPatientAsync(Guid patientId, CancellationToken ct = default)
        => db.IntakeDocumentGroups.Include(x => x.Files.Where(f => f.DeletedAt == null))
            .Where(x => x.PatientId == patientId)
            .OrderByDescending(x => x.UploadedAt)
            .ToListAsync(ct);

    public async Task<List<(Guid Id, Guid PatientId, string DocumentType, string TypeLabelFa, int FileCount)>>
        ListDocumentGroupSummariesByPatientAsync(Guid patientId, CancellationToken ct = default)
    {
        var rows = await db.IntakeDocumentGroups.AsNoTracking()
            .Where(x => x.PatientId == patientId)
            .OrderByDescending(x => x.UploadedAt)
            .Select(g => new
            {
                g.Id,
                g.PatientId,
                g.DocumentType,
                g.TypeLabelFa,
                FileCount = g.Files.Count(f => f.DeletedAt == null)
            })
            .ToListAsync(ct);
        return rows.Select(r => (r.Id, r.PatientId, r.DocumentType, r.TypeLabelFa, r.FileCount)).ToList();
    }

    public Task<List<PatientPhoto>> ListPhotosByPatientAsync(Guid patientId, CancellationToken ct = default)
        => db.PatientPhotos.Where(x => x.PatientId == patientId && x.DeletedAt == null)
            .OrderByDescending(x => x.CapturedAt).ToListAsync(ct);

    public Task<List<PatientPhoto>> ListPhotosBySessionAsync(Guid sessionId, CancellationToken ct = default)
        => db.PatientPhotos.Where(x => x.SessionId == sessionId && x.DeletedAt == null)
            .OrderBy(x => x.CapturedAt).ToListAsync(ct);

    public Task<PatientPhoto?> GetLatestPortraitAsync(Guid patientId, CancellationToken ct = default)
        => db.PatientPhotos
            .Where(x => x.PatientId == patientId && x.Kind == UserPhotoKind.Portrait && x.DeletedAt == null)
            .OrderByDescending(x => x.CapturedAt)
            .FirstOrDefaultAsync(ct);

    public Task<PatientPhoto?> GetPhotoAsync(Guid photoId, CancellationToken ct = default)
        => db.PatientPhotos.FirstOrDefaultAsync(x => x.Id == photoId, ct);

    public Task<List<IntakeDocumentFile>> ListDocumentFilesByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken ct = default)
        => db.IntakeDocumentFiles.Include(x => x.Group).ThenInclude(g => g.Patient).ThenInclude(p => p.Person)
            .Where(x => ids.Contains(x.Id)).ToListAsync(ct);

    public Task<List<PatientPhoto>> ListPhotosByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken ct = default)
        => db.PatientPhotos.Include(x => x.Patient).ThenInclude(p => p.Person)
            .Where(x => ids.Contains(x.Id)).ToListAsync(ct);

    public Task<List<IntakeDocumentFile>> ListVaultDocumentFilesAsync(bool trashOnly, int take, CancellationToken ct = default)
    {
        var q = db.IntakeDocumentFiles
            .Include(x => x.Group).ThenInclude(g => g.Patient).ThenInclude(p => p.Person)
            .AsQueryable();
        q = trashOnly ? q.Where(x => x.DeletedAt != null) : q.Where(x => x.DeletedAt == null);
        return q.OrderByDescending(x => x.CreatedAt).Take(take).ToListAsync(ct);
    }

    public Task<List<PatientPhoto>> ListVaultPhotosAsync(bool trashOnly, int take, CancellationToken ct = default)
    {
        var q = db.PatientPhotos.Include(x => x.Patient).ThenInclude(p => p.Person).AsQueryable();
        q = trashOnly ? q.Where(x => x.DeletedAt != null) : q.Where(x => x.DeletedAt == null);
        return q.OrderByDescending(x => x.CapturedAt).Take(take).ToListAsync(ct);
    }

    public Task<PatientPhoto?> FindPhotoByStorageKeyAsync(string storageKey, CancellationToken ct = default)
    {
        // یک کلید ممکن است هم پرتره و هم fraud_confirm باشد؛ پرتره اولویت دارد تا Owner بتواند دانلود کند
        var key = (storageKey ?? "").Replace('\\', '/').Trim();
        return db.PatientPhotos.Include(x => x.Patient)
            .Where(x => x.StorageKey == key || x.StorageKey == storageKey)
            .OrderBy(x => x.Kind == UserPhotoKind.Portrait ? 0 : 1)
            .ThenByDescending(x => x.CapturedAt)
            .FirstOrDefaultAsync(ct);
    }

    public Task<IntakeDocumentFile?> FindDocumentFileByStorageKeyAsync(string storageKey, CancellationToken ct = default)
        => db.IntakeDocumentFiles.Include(x => x.Group).ThenInclude(g => g.Patient)
            .FirstOrDefaultAsync(x => x.StorageKey == storageKey, ct);
}

public sealed class PlatformRepository(NabzDbContext db) : IPlatformRepository
{
    public Task<PlatformSettings?> GetSettingsAsync(CancellationToken ct = default)
        => db.PlatformSettings.OrderBy(x => x.CreatedAt).FirstOrDefaultAsync(ct);

    public async Task AddSettingsAsync(PlatformSettings settings, CancellationToken ct = default)
        => await db.PlatformSettings.AddAsync(settings, ct);

    public async Task AddAuditAsync(PlatformAuditEntry entry, CancellationToken ct = default)
        => await db.PlatformAuditEntries.AddAsync(entry, ct);

    public Task<List<PlatformAuditEntry>> ListAuditAsync(int take, CancellationToken ct = default)
        => db.PlatformAuditEntries.OrderByDescending(x => x.At).Take(take).ToListAsync(ct);
}

public sealed class SmsCampaignTemplateRepository(NabzDbContext db) : ISmsCampaignTemplateRepository
{
    public Task<SmsCampaignTemplate?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.SmsCampaignTemplates.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<SmsCampaignTemplate?> GetByCodeAsync(string code, CancellationToken ct = default)
        => db.SmsCampaignTemplates.FirstOrDefaultAsync(x => x.Code == code, ct);

    public Task<List<SmsCampaignTemplate>> ListAsync(bool activeOnly, CancellationToken ct = default)
    {
        var q = db.SmsCampaignTemplates.AsQueryable();
        if (activeOnly) q = q.Where(x => x.IsActive);
        return q.OrderBy(x => x.SortOrder).ThenBy(x => x.Title).ToListAsync(ct);
    }

    public async Task AddAsync(SmsCampaignTemplate template, CancellationToken ct = default)
        => await db.SmsCampaignTemplates.AddAsync(template, ct);
}

public sealed class ReportTemplateRepository(NabzDbContext db) : IReportTemplateRepository
{
    public Task<ReportTemplate?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.ReportTemplates.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<ReportTemplate?> GetByClinicAndCodeAsync(Guid clinicId, string code, int? version = null, CancellationToken ct = default)
    {
        var q = db.ReportTemplates.Where(x => x.ClinicId == clinicId && x.Code == code);
        if (version is int v)
            q = q.Where(x => x.Version == v);
        return q.OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);
    }

    public Task<List<ReportTemplate>> ListByClinicAsync(Guid clinicId, bool publishedOnly, CancellationToken ct = default)
    {
        var q = db.ReportTemplates.Where(x => x.ClinicId == clinicId);
        if (publishedOnly)
            q = q.Where(x => x.Status == Nabz.Domain.Enums.ReportTemplateStatus.Published);
        return q.OrderBy(x => x.Title).ThenByDescending(x => x.Version).ToListAsync(ct);
    }

    public async Task AddAsync(ReportTemplate template, CancellationToken ct = default)
        => await db.ReportTemplates.AddAsync(template, ct);
}

public sealed class StaffNoticeRepository(NabzDbContext db) : IStaffNoticeRepository
{
    public async Task AddAsync(StaffNotice notice, CancellationToken ct = default)
        => await db.StaffNotices.AddAsync(notice, ct);

    public Task<StaffNotice?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.StaffNotices.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<StaffNotice?> FindOpenByKindPatientAsync(string kind, Guid patientId, CancellationToken ct = default)
        => db.StaffNotices.FirstOrDefaultAsync(
            x => x.Kind == kind && x.PatientId == patientId && !x.Acknowledged, ct);

    public Task<List<StaffNotice>> ListAsync(
        string audienceRole, Guid? clinicId, bool? acknowledged, int take, CancellationToken ct = default)
    {
        var role = audienceRole.Trim();
        var q = db.StaffNotices.AsQueryable()
            // نقش مخاطب در AudienceRoles با کاما؛ Contains ساده برای Admin داخل Platform نیست
            .Where(x => ("," + x.AudienceRoles + ",").Contains("," + role + ","));
        if (clinicId.HasValue)
            q = q.Where(x => x.ClinicId == null || x.ClinicId == clinicId.Value);
        if (acknowledged.HasValue)
            q = q.Where(x => x.Acknowledged == acknowledged.Value);
        return q.OrderByDescending(x => x.CreatedAt).Take(take).ToListAsync(ct);
    }
}

public sealed class ApiAbuseRepository(NabzDbContext db) : IApiAbuseRepository
{
    public async Task AddAsync(ApiAbuseIncident incident, CancellationToken ct = default)
        => await db.ApiAbuseIncidents.AddAsync(incident, ct);

    public Task<ApiAbuseIncident?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.ApiAbuseIncidents.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<List<ApiAbuseIncident>> ListAsync(bool? acknowledged, int take, CancellationToken ct = default)
    {
        var q = db.ApiAbuseIncidents.AsQueryable();
        if (acknowledged.HasValue)
            q = q.Where(x => x.Acknowledged == acknowledged.Value);
        return q.OrderByDescending(x => x.CreatedAt).Take(take).ToListAsync(ct);
    }
}

public sealed class ContractDayQuotaRepository(NabzDbContext db) : IContractDayQuotaRepository
{
    public Task<ContractDayQuota?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.ContractDayQuotas.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<ContractDayQuota?> GetByContractDateAsync(Guid contractId, DateOnly date, CancellationToken ct = default)
        => db.ContractDayQuotas.FirstOrDefaultAsync(x => x.ContractId == contractId && x.Date == date, ct);

    public Task<List<ContractDayQuota>> ListByContractAsync(Guid contractId, CancellationToken ct = default)
        => db.ContractDayQuotas.Where(x => x.ContractId == contractId).OrderBy(x => x.Date).ToListAsync(ct);

    public async Task AddAsync(ContractDayQuota row, CancellationToken ct = default)
        => await db.ContractDayQuotas.AddAsync(row, ct);

    public void Remove(ContractDayQuota row) => db.ContractDayQuotas.Remove(row);
}

public sealed class DayVisitStationRepository(NabzDbContext db) : IDayVisitStationRepository
{
    public Task<DayVisitStation?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.DayVisitStations.Include(x => x.Patient).ThenInclude(p => p!.Person)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<List<DayVisitStation>> ListByPatientDateAsync(Guid patientId, DateOnly visitDate, CancellationToken ct = default)
        => db.DayVisitStations.Where(x => x.PatientId == patientId && x.VisitDate == visitDate)
            .OrderBy(x => x.StepOrder).ToListAsync(ct);

    public Task<List<DayVisitStation>> ListQueueAsync(
        Guid clinicId, string roomCode, DateOnly visitDate, CancellationToken ct = default)
    {
        var code = roomCode.Trim();
        return db.DayVisitStations
            .Include(x => x.Patient).ThenInclude(p => p!.Person)
            .Where(x => x.ClinicId == clinicId && x.VisitDate == visitDate && x.RoomCode == code
                        && (x.Status == DayVisitStationStatuses.Waiting
                            || x.Status == DayVisitStationStatuses.CheckedIn
                            || x.Status == DayVisitStationStatuses.InProgress))
            .OrderBy(x => x.StepOrder).ThenBy(x => x.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task AddAsync(DayVisitStation row, CancellationToken ct = default)
        => await db.DayVisitStations.AddAsync(row, ct);
}

public sealed class CompanionLinkRepository(NabzDbContext db) : ICompanionLinkRepository
{
    private static IQueryable<CompanionLink> WithNav(IQueryable<CompanionLink> q)
        => q.Include(x => x.Patient).ThenInclude(p => p!.Person)
            .Include(x => x.CompanionUser).ThenInclude(u => u!.Person);

    public Task<CompanionLink?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => WithNav(db.CompanionLinks).FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<CompanionLink?> FindAsync(Guid companionUserId, Guid patientId, CancellationToken ct = default)
        => WithNav(db.CompanionLinks)
            .FirstOrDefaultAsync(x => x.CompanionUserId == companionUserId && x.PatientId == patientId, ct);

    public Task<List<CompanionLink>> ListByCompanionUserAsync(Guid companionUserId, CancellationToken ct = default)
        => WithNav(db.CompanionLinks)
            .Where(x => x.CompanionUserId == companionUserId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

    public async Task AddAsync(CompanionLink row, CancellationToken ct = default)
        => await db.CompanionLinks.AddAsync(row, ct);

    public void Remove(CompanionLink row) => db.CompanionLinks.Remove(row);
}
