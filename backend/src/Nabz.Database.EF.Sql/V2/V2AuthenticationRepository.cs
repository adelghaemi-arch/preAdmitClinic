/*
 File: backend/src/Nabz.Database.EF.Sql/V2/V2AuthenticationRepository.cs
 Description: Login identity, credential, challenge and session persistence in shared transactions
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using Microsoft.EntityFrameworkCore;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Database.EF.Sql.V2;

public sealed class V2AuthenticationRepository(V2DbContext db) : IAuthenticationRepository
{
    private DbSet<T> Set<T>() where T : class => db.Set<T>();
    public Task<LoginIdentity?> FindByNationalIdAsync(string id, CancellationToken ct) =>
        (from a in Set<Account>().AsNoTracking() join p in Set<Person>().AsNoTracking() on a.PersonId equals p.Id
         where a.IsActive && p.NationalId == id && p.MergedIntoPersonId == null
         select new LoginIdentity(a, p)).SingleOrDefaultAsync(ct);
    public Task<LoginIdentity?> FindByAccountIdAsync(long id, CancellationToken ct) =>
        (from a in Set<Account>().AsNoTracking() join p in Set<Person>().AsNoTracking() on a.PersonId equals p.Id
         where a.IsActive && a.Id == id && p.MergedIntoPersonId == null
         select new LoginIdentity(a, p)).SingleOrDefaultAsync(ct);
    public Task<AccountCredential?> FindCredentialAsync(long accountId, CancellationToken ct) =>
        Set<AccountCredential>().SingleOrDefaultAsync(x => x.AccountId == accountId, ct);
    public Task<LoginChallenge?> FindChallengeAsync(Guid id, CancellationToken ct) =>
        Set<LoginChallenge>().SingleOrDefaultAsync(x => x.PublicId == id, ct);
    public async Task<IReadOnlyList<LoginChallenge>> RecentChallengesAsync(long accountId, DateTimeOffset since, CancellationToken ct) =>
        await Set<LoginChallenge>().Where(x => x.AccountId == accountId && x.CreatedAt >= since).ToListAsync(ct);
    public void AddCredential(AccountCredential credential) => Set<AccountCredential>().Add(credential);
    public void AddChallenge(LoginChallenge challenge) => Set<LoginChallenge>().Add(challenge);
    public void AddSession(Session session) => Set<Session>().Add(session);
}
