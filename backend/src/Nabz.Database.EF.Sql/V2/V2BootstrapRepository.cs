/*
 File: backend/src/Nabz.Database.EF.Sql/V2/V2BootstrapRepository.cs
 Description: Transactional one-time initial account and hospital profile persistence
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using Microsoft.EntityFrameworkCore;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Database.EF.Sql.V2;

public sealed class V2BootstrapRepository(V2DbContext db) : IBootstrapRepository
{
    // بررسی در تراکنش Serializable انجام می‌شود؛ حساب/پروفایل موجود هرگز بازنویسی نمی‌شود.
    public async Task<bool> IsInitialIdentityStateEmptyAsync(CancellationToken ct) =>
        !await db.Set<Person>().AnyAsync(ct) &&
        !await db.Set<Account>().AnyAsync(ct) &&
        !await db.Set<RoleAssignment>().AnyAsync(ct) &&
        !await db.Set<HospitalProfile>().AnyAsync(ct) &&
        !await db.Set<AccountCredential>().AnyAsync(ct) &&
        !await db.Set<HealthRecord>().AnyAsync(ct);

    public void AddPerson(Person person) => db.Add(person);
    public void AddAccount(Account account) => db.Add(account);
    public void AddRecord(HealthRecord record) => db.Add(record);
    public void AddRole(RoleAssignment role) => db.Add(role);
    public void AddCredential(AccountCredential credential) => db.Add(credential);
    public void AddHospitalProfile(HospitalProfile profile) => db.Add(profile);
}
