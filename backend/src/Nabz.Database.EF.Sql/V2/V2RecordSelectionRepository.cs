/*
 File: backend/src/Nabz.Database.EF.Sql/V2/V2RecordSelectionRepository.cs
 Description: SQL-paged record selection limited to explicit current access
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using Microsoft.EntityFrameworkCore;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Database.EF.Sql.V2;

public sealed class V2RecordSelectionRepository(V2DbContext db) : IRecordSelectionRepository
{
    private IQueryable<SelectableRecordDto> Query(Actor actor, DateTimeOffset now, Guid? recordId = null)
    {
        const RecordScope companionScopes = RecordScope.Profile | RecordScope.Appointment | RecordScope.Form |
            RecordScope.Journey | RecordScope.Result | RecordScope.Report | RecordScope.FollowUp | RecordScope.File;
        var isOwner = actor.Roles.Contains(Role.Owner);
        var isCompanion = actor.Roles.Contains(Role.Companion);
        var grants = db.Set<RecordGrant>().AsNoTracking().Where(g => g.AccountId == actor.AccountId && g.State == GrantState.Active &&
            g.ApprovedByAccountId != null && g.RevokedAt == null && (g.ValidUntil == null || g.ValidUntil > now) &&
            (g.Scopes & companionScopes) != RecordScope.None);
        // هیچ اتصال بر اساس موبایل وجود ندارد و نام فقط در صورت داشتن مجوز Profile از SQL برمی‌گردد.
        return
            from record in db.Set<HealthRecord>().AsNoTracking()
            join person in db.Set<Person>().AsNoTracking() on record.PersonId equals person.Id
            where person.MergedIntoPersonId == null && (recordId == null || record.PublicId == recordId)
            let own = isOwner && record.PersonId == actor.PersonId
            let consent = isCompanion && grants.Any(g => g.HealthRecordId == record.Id)
            where own || consent
            let profile = own || (isCompanion && grants.Any(g => g.HealthRecordId == record.Id && (g.Scopes & RecordScope.Profile) != RecordScope.None))
            orderby own descending, record.Id
            select new SelectableRecordDto(record.PublicId, own, profile, profile ? person.FirstName : null, profile ? person.LastName : null);
    }

    public Task<SelectableRecordDto?> FindAuthorizedAsync(Actor actor, Guid recordId, DateTimeOffset now, CancellationToken ct) =>
        Query(actor, now, recordId).SingleOrDefaultAsync(ct);

    public async Task<SelectableRecordPage> ListAuthorizedAsync(Actor actor, int page, int pageSize, DateTimeOffset now, CancellationToken ct)
    {
        var items = await Query(actor, now).Skip((page - 1) * pageSize).Take(pageSize + 1).ToListAsync(ct);
        return new(items.Take(pageSize).ToArray(), page, items.Count > pageSize);
    }
}
