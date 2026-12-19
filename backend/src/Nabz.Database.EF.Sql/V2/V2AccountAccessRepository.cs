/*
 File: backend/src/Nabz.Database.EF.Sql/V2/V2AccountAccessRepository.cs
 Description: Account and consent data access within the shared V2 transaction
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using Microsoft.EntityFrameworkCore;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Database.EF.Sql.V2;

public sealed class V2AccountAccessRepository(V2DbContext db) : IAccountAccessRepository
{
    private DbSet<T> Set<T>() where T : class => db.Set<T>();
    public Task<Person?> FindPersonAsync(Guid id, CancellationToken ct) =>
        Set<Person>().AsNoTracking().SingleOrDefaultAsync(p => p.PublicId == id, ct);
    public Task<Account?> FindActiveAccountForPersonAsync(long personId, CancellationToken ct) =>
        Set<Account>().AsNoTracking().SingleOrDefaultAsync(a => a.PersonId == personId && a.IsActive, ct);
    public Task<Account?> FindAccountAsync(Guid id, CancellationToken ct) => Set<Account>().AsNoTracking().SingleOrDefaultAsync(a => a.PublicId == id, ct);
    public Task<Account?> FindActiveAccountAsync(Guid id, CancellationToken ct) =>
        Set<Account>().AsNoTracking().SingleOrDefaultAsync(a => a.PublicId == id && a.IsActive, ct);
    public Task<HealthRecord?> FindRecordAsync(Guid id, CancellationToken ct) =>
        Set<HealthRecord>().AsNoTracking().SingleOrDefaultAsync(r => r.PublicId == id, ct);
    public Task<bool> HasActiveRoleAsync(long accountId, Role role, DateTimeOffset now, CancellationToken ct) =>
        (from r in Set<RoleAssignment>() join a in Set<Account>() on r.AccountId equals a.Id
         where a.IsActive && a.Id == accountId && r.Role == role && r.ContractId == null && r.RevokedAt == null
             && (r.ValidUntil == null || r.ValidUntil > now)
         select r.Id).AnyAsync(ct);
    public async Task<IReadOnlyList<RecordGrant>> FindActiveGrantsAsync(long recordId, long accountId, CancellationToken ct) =>
        await Set<RecordGrant>().Where(g => g.HealthRecordId == recordId && g.AccountId == accountId &&
            g.State == GrantState.Active && g.RevokedAt == null).ToListAsync(ct);
    public Task<Session?> FindSessionAsync(long accountId, string tokenHash, CancellationToken ct) =>
        Set<Session>().SingleOrDefaultAsync(s => s.AccountId == accountId && s.TokenHash == tokenHash, ct);
    public void AddAccount(Account account) => Set<Account>().Add(account);
    public void AddRole(RoleAssignment role) => Set<RoleAssignment>().Add(role);
    public void AddGrant(RecordGrant grant) => Set<RecordGrant>().Add(grant);
}
