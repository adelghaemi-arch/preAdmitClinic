/*
 File: backend/src/Nabz.Database.EF.Sql/V2/V2Repositories.cs
 Description: SQL persistence and transactional boundaries for V2 use cases
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Database.EF.Sql.V2;

public sealed class V2Repositories(V2DbContext db) : IAccessRepository, ICareRepository, ICommandRepository, IV2UnitOfWork
{
    private DbSet<T> Set<T>() where T : class => db.Set<T>();
    public async Task<Actor?> FindActorByTokenHashAsync(string tokenHash, DateTimeOffset now, CancellationToken ct)
    {
        var account = await (from s in Set<Session>().AsNoTracking()
                             join a in Set<Account>().AsNoTracking() on s.AccountId equals a.Id
                             where s.TokenHash == tokenHash && s.RevokedAt == null && s.ExpiresAt > now && a.IsActive
                             select a).SingleOrDefaultAsync(ct);
        if (account is null) return null;
        var roles = await Set<RoleAssignment>().AsNoTracking().Where(x => x.AccountId == account.Id && x.ContractId == null && x.RevokedAt == null && (x.ValidUntil == null || x.ValidUntil > now)).Select(x => x.Role).ToListAsync(ct);
        return new(account.Id, account.PersonId, roles.ToHashSet());
    }
    public Task<long?> GetRecordPersonIdAsync(long id, CancellationToken ct) => Set<HealthRecord>().AsNoTracking().Where(x => x.Id == id).Select(x => (long?)x.PersonId).SingleOrDefaultAsync(ct);
    public Task<bool> HasActiveClinicalResponsibilityAsync(long accountId, long recordId, DateTimeOffset now, CancellationToken ct) =>
        (from ep in Set<CareEpisode>() join a in Set<Account>() on ep.ResponsibleAccountId equals a.Id
         join r in Set<RoleAssignment>() on a.Id equals r.AccountId
         where ep.HealthRecordId == recordId && ep.State != EpisodeState.Dispositioned && a.Id == accountId && a.IsActive
             && r.Role == Role.Clinician && r.ContractId == null && r.RevokedAt == null && (r.ValidUntil == null || r.ValidUntil > now)
         select ep.Id).AnyAsync(ct);
    public async Task<RecordScope> GetGrantedScopesAsync(long accountId, long recordId, DateTimeOffset now, CancellationToken ct)
    {
        var scopes = await (from g in Set<RecordGrant>().AsNoTracking()
                            join a in Set<Account>().AsNoTracking() on g.AccountId equals a.Id
                            where a.IsActive && g.AccountId == accountId && g.HealthRecordId == recordId && g.State == GrantState.Active
                                && g.ApprovedByAccountId != null && g.RevokedAt == null && (g.ValidUntil == null || g.ValidUntil > now)
                            select g.Scopes).ToListAsync(ct);
        return scopes.Aggregate(RecordScope.None, (a, b) => a | b);
    }
    public Task<Person?> FindPersonAsync(string nationalId, CancellationToken ct) => Set<Person>().SingleOrDefaultAsync(x => x.NationalId == nationalId, ct);
    public Task<HealthRecord?> FindRecordByPersonAsync(long id, CancellationToken ct) => Set<HealthRecord>().SingleOrDefaultAsync(x => x.PersonId == id, ct);
    public Task<HealthRecord?> FindRecordAsync(Guid id, CancellationToken ct) => Set<HealthRecord>().AsNoTracking().SingleOrDefaultAsync(x => x.PublicId == id, ct);
    public Task<Person?> GetPersonAsync(long id, CancellationToken ct) => Set<Person>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<Contract?> GetContractAsync(long id, CancellationToken ct) => Set<Contract>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<ContractMember?> FindMembershipAsync(long contractId, long personId, CancellationToken ct) => Set<ContractMember>().SingleOrDefaultAsync(x => x.ContractId == contractId && x.PersonId == personId, ct);
    public Task<CareEpisode?> FindEpisodeAsync(Guid id, CancellationToken ct) => Set<CareEpisode>().SingleOrDefaultAsync(x => x.PublicId == id, ct);
    public Task<CareEpisode?> FindMembershipEpisodeAsync(long id, CancellationToken ct) => Set<CareEpisode>().SingleOrDefaultAsync(x => x.ContractMemberId == id, ct);
    public Task<long?> GetFallbackPhysicianAsync(CancellationToken ct) => Set<HospitalProfile>().AsNoTracking().Select(x => (long?)x.FallbackPhysicianAccountId).SingleOrDefaultAsync(ct);
    public Task<bool> IsActivePhysicianAsync(long id, DateTimeOffset now, CancellationToken ct) =>
        (from r in Set<RoleAssignment>().AsNoTracking() join a in Set<Account>().AsNoTracking() on r.AccountId equals a.Id
         where r.AccountId == id && a.IsActive && r.Role == Role.Clinician && r.RevokedAt == null && (r.ValidUntil == null || r.ValidUntil > now)
         select r.Id).AnyAsync(ct);
    public Task<ProcessDefinitionVersion?> FindProcessVersionAsync(long id, CancellationToken ct) => Set<ProcessDefinitionVersion>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<ProcessKind?> GetProcessKindAsync(long id, CancellationToken ct) => Set<ProcessDefinition>().AsNoTracking().Where(x => x.Id == id).Select(x => (ProcessKind?)x.Kind).SingleOrDefaultAsync(ct);
    public Task<bool> IsProcessInPathwayAsync(long pathway, long definition, CancellationToken ct) => Set<PathwayProcess>().AsNoTracking().AnyAsync(x => x.PathwayVersionId == pathway && x.ProcessDefinitionVersionId == definition, ct);
    public Task<ProcessInstance?> FindProcessAsync(Guid id, CancellationToken ct) => Set<ProcessInstance>().SingleOrDefaultAsync(x => x.PublicId == id, ct);
    public Task<bool> HasActiveProcessAsync(long personId, bool child, CancellationToken ct) => Set<ProcessInstance>().AnyAsync(x => x.PersonId == personId && x.IsActive && (child ? x.ParentId != null : x.ParentId == null), ct);
    public Task<Observation?> FindObservationAsync(long id, CancellationToken ct) => Set<Observation>().SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<RecordEntry?> FindEntryAsync(long id, CancellationToken ct) => Set<RecordEntry>().SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<EntryVersion?> GetLatestEntryVersionAsync(long id, CancellationToken ct) => Set<EntryVersion>().Where(x => x.RecordEntryId == id).OrderByDescending(x => x.Revision).FirstOrDefaultAsync(ct);
    public Task<bool> ConceptExistsAsync(long id, CancellationToken ct) => Set<Concept>().AnyAsync(x => x.Id == id, ct);
    public Task<CommandReceipt?> FindReceiptAsync(long actorId, Guid commandId, CancellationToken ct) => Set<CommandReceipt>().AsNoTracking().SingleOrDefaultAsync(x => x.ActorAccountId == actorId && x.CommandId == commandId, ct);
    public void AddPerson(Person x) => Set<Person>().Add(x);
    public void AddRecord(HealthRecord x) => Set<HealthRecord>().Add(x);
    public void AddMember(ContractMember x) => Set<ContractMember>().Add(x);
    public void AddEpisode(CareEpisode x) => Set<CareEpisode>().Add(x);
    public void AddDuplicateCase(DuplicateCase x) => Set<DuplicateCase>().Add(x);
    public void AddProcess(ProcessInstance x) => Set<ProcessInstance>().Add(x);
    public void AddWorkflowEvent(WorkflowEvent x) => Set<WorkflowEvent>().Add(x);
    public void AddEntry(RecordEntry x) => Set<RecordEntry>().Add(x);
    public void AddObservation(Observation x) => Set<Observation>().Add(x);
    public void AddEntryVersion(EntryVersion x) => Set<EntryVersion>().Add(x);
    public void AddEntryDecision(EntryDecision x) => Set<EntryDecision>().Add(x);
    public void AddReceipt(CommandReceipt x) => Set<CommandReceipt>().Add(x);
    public void AddAudit(AuditEvent x) => Set<AuditEvent>().Add(x);
    public void AddOutbox(OutboxMessage x) => Set<OutboxMessage>().Add(x);
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var result = await action(ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException) { throw new ConflictException("concurrent_update"); }
        // EF ممکن است deadlock را در InvalidOperationException و سپس DbUpdateException بپیچد.
        // کل تراکنش برمی‌گردد؛ retry فقط در سطح فرمان با شناسه idempotency انجام می‌شود.
        catch (Exception e) when (ContainsSqlError(e, 1205)) { throw new ConflictException("concurrent_update_retry"); }
        catch (Exception e) when (ContainsSqlError(e, 2601, 2627)) { throw new ConflictException("concurrent_or_duplicate"); }
        finally { db.ChangeTracker.Clear(); }
    }

    private static bool ContainsSqlError(Exception exception, params int[] numbers)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
            if (current is SqlException sql && sql.Errors.Cast<SqlError>().Any(error => numbers.Contains(error.Number)))
                return true;
        return false;
    }
}

public static class V2DatabaseRegistration
{
    public static IServiceCollection AddV2Database(this IServiceCollection services, string cs)
    {
        services.AddDbContext<V2DbContext>(o => o.UseSqlServer(cs));
        services.AddScoped<V2Repositories>();
        services.AddScoped<IAuthenticationRepository, V2AuthenticationRepository>();
        services.AddScoped<IRecordSelectionRepository, V2RecordSelectionRepository>();
        services.AddScoped<IAttendanceRepository, V2AttendanceRepository>();
        services.AddScoped<IAppointmentRepository, V2AppointmentRepository>();
    services.AddScoped<IOperationsRepository, V2OperationsRepository>();
        services.AddScoped<IAccountAccessRepository, V2AccountAccessRepository>();
        services.AddScoped<IAccessRepository>(s => s.GetRequiredService<V2Repositories>());
        services.AddScoped<ICareRepository>(s => s.GetRequiredService<V2Repositories>());
        services.AddScoped<ICommandRepository>(s => s.GetRequiredService<V2Repositories>());
        services.AddScoped<IV2UnitOfWork>(s => s.GetRequiredService<V2Repositories>());
        return services;
    }
}
