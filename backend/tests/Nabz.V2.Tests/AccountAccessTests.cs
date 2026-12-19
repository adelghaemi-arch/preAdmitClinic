/*
 File: backend/tests/Nabz.V2.Tests/AccountAccessTests.cs
 Description: Authorization boundaries and reversible consent unit tests
 Parent Dependencies: Nabz.Application, Nabz.Infrastructure
*/
using System.Security.Cryptography;
using System.Text;
using Nabz.Application.V2;
using Nabz.Domain.V2;
using Nabz.Infrastructure.V2;
using Xunit;

namespace Nabz.V2.Tests;

public sealed class AccountAccessTests
{
    [Fact]
    public async Task ProvisioningDoesNotGrantProductAdminOrCreateDuplicateActiveAccount()
    {
        var store = new Store();
        var service = store.Service();
        await Assert.ThrowsAsync<DomainRuleException>(() => service.ProvisionAsync(store.Admin, new(Guid.NewGuid(), store.Candidate.PublicId, Role.ProductAdmin), default));
        var result = await service.ProvisionAsync(store.Admin, new(Guid.NewGuid(), store.Candidate.PublicId, Role.Owner), default);
        Assert.Equal(Role.Owner, result.Value.InitialRole);
        Assert.Single(store.CreatedAccounts);
        Assert.Single(store.CreatedRoles);
        await Assert.ThrowsAsync<ConflictException>(() => service.ProvisionAsync(store.Admin, new(Guid.NewGuid(), store.Candidate.PublicId, Role.Owner), default));
    }

    [Fact]
    public async Task ConsentCannotBeCreatedByAnotherOwnerOrTechnicalAdmin()
    {
        var store = new Store();
        var command = new GrantCompanionCommand(Guid.NewGuid(), store.Record.PublicId, store.Companion.PublicId, RecordScope.Appointment, null);
        await Assert.ThrowsAsync<AccessDeniedException>(() => store.Service().GrantAsync(store.Admin, command, default));
        var otherOwner = new Actor(8, 999, new HashSet<Role> { Role.Owner });
        await Assert.ThrowsAsync<AccessDeniedException>(() => store.Service().GrantAsync(otherOwner, command, default));
        Assert.Empty(store.Grants);
    }

    [Fact]
    public async Task ConsentCannotGrantClinicalScopeAndReplacementPreservesHistory()
    {
        var store = new Store();
        var service = store.Service();
        var clinical = new GrantCompanionCommand(Guid.NewGuid(), store.Record.PublicId, store.Companion.PublicId, RecordScope.Clinical, null);
        await Assert.ThrowsAsync<DomainRuleException>(() => service.GrantAsync(store.Owner, clinical, default));
        var first = clinical with { CommandId = Guid.NewGuid(), Scopes = RecordScope.Appointment };
        await service.GrantAsync(store.Owner, first, default);
        await service.GrantAsync(store.Owner, first with { CommandId = Guid.NewGuid(), Scopes = RecordScope.Form }, default);
        Assert.Equal(2, store.Grants.Count);
        Assert.Equal(GrantState.Revoked, store.Grants[0].State);
        Assert.Equal(RecordScope.Form, store.Grants[1].Scopes);
        Assert.Equal(GrantState.Active, store.Grants[1].State);
        store.Companion.IsActive = false;
        // لغو رضایت حتی برای حساب غیرفعال ضروری است تا فعال‌سازی دوباره دسترسی قبلی را بازنگرداند.
        await service.RevokeAsync(store.Owner, new(Guid.NewGuid(), store.Record.PublicId, store.Companion.PublicId), default);
        Assert.All(store.Grants, grant => Assert.Equal(GrantState.Revoked, grant.State));
    }

    [Fact]
    public async Task LogoutRevokesOnlyTheAuthenticatedAccountAndSession()
    {
        var store = new Store();
        var service = store.Service();
        await Assert.ThrowsAsync<AccessDeniedException>(() => service.LogoutAsync(store.Admin, "example-token", default));
        await service.LogoutAsync(store.Owner, "example-token", default);
        Assert.NotNull(store.Session.RevokedAt);
        Assert.Single(store.Audits.Where(x => x.Action == "session_revoked"));
        await service.LogoutAsync(store.Owner, "example-token", default);
        Assert.Single(store.Audits.Where(x => x.Action == "session_revoked"));
    }

    [Fact]
    public async Task RevokedCompanionRoleCannotUseAnOtherwiseActiveGrant()
    {
        var port = new AccessPort { Grant = RecordScope.Appointment };
        var service = new AccessService(port, TimeProvider.System);
        var companion = new Actor(3, 30, new HashSet<Role> { Role.Companion });
        Assert.True(await service.CanAccessRecordAsync(companion, 10, RecordScope.Appointment, default));
        Assert.False(await service.CanAccessRecordAsync(companion with { Roles = new HashSet<Role> { Role.Owner } }, 10, RecordScope.Appointment, default));
        port.Grant = RecordScope.Clinical;
        Assert.False(await service.CanAccessRecordAsync(companion, 10, RecordScope.Clinical, default));
        var doctor = new Actor(4, 40, new HashSet<Role> { Role.Clinician });
        Assert.False(await service.CanAccessRecordAsync(doctor, 10, RecordScope.Clinical, default));
        port.Responsible = true;
        Assert.True(await service.CanAccessRecordAsync(doctor, 10, RecordScope.Clinical, default));
    }

    private sealed class AccessPort : IAccessRepository
    {
        public RecordScope Grant { get; set; }
        public bool Responsible { get; set; }
        public Task<Actor?> FindActorByTokenHashAsync(string hash, DateTimeOffset now, CancellationToken ct) => Task.FromResult<Actor?>(null);
        public Task<long?> GetRecordPersonIdAsync(long id, CancellationToken ct) => Task.FromResult<long?>(20);
        public Task<RecordScope> GetGrantedScopesAsync(long accountId, long recordId, DateTimeOffset now, CancellationToken ct) => Task.FromResult(Grant);
        public Task<bool> HasActiveClinicalResponsibilityAsync(long accountId, long recordId, DateTimeOffset now, CancellationToken ct) => Task.FromResult(Responsible);
    }

    private sealed class Store : IAccountAccessRepository, ICommandRepository, IV2UnitOfWork
    {
        public Actor Admin { get; } = new(1, 10, new HashSet<Role> { Role.HospitalAdmin });
        public Actor Owner { get; } = new(2, 20, new HashSet<Role> { Role.Owner });
        public Person Candidate { get; } = new() { Id = 40 };
        public Account Companion { get; } = new() { Id = 3, PersonId = 30 };
        public HealthRecord Record { get; } = new() { Id = 11, PersonId = 20 };
        public Session Session { get; } = new() { Id = 12, AccountId = 2,
            TokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("example-token"))) };
        public List<Account> CreatedAccounts { get; } = [];
        public List<RoleAssignment> CreatedRoles { get; } = [];
        public List<RecordGrant> Grants { get; } = [];
        public List<AuditEvent> Audits { get; } = [];
        private readonly List<CommandReceipt> receipts = [];
        public AccountAccessService Service() => new(this, this, this, new CommandExecution(this, this), TimeProvider.System);
        public Task<Person?> FindPersonAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Candidate.PublicId ? Candidate : null);
        public Task<Account?> FindActiveAccountForPersonAsync(long personId, CancellationToken ct) => Task.FromResult(CreatedAccounts.SingleOrDefault(a => a.PersonId == personId && a.IsActive));
        public Task<Account?> FindAccountAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Companion.PublicId ? Companion : null);
        public Task<Account?> FindActiveAccountAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Companion.PublicId && Companion.IsActive ? Companion : null);
        public Task<HealthRecord?> FindRecordAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Record.PublicId ? Record : null);
        public Task<bool> HasActiveRoleAsync(long accountId, Role role, DateTimeOffset now, CancellationToken ct) =>
            Task.FromResult((accountId == Admin.AccountId && role == Role.HospitalAdmin) ||
                (accountId == Owner.AccountId && role == Role.Owner) || (accountId == Companion.Id && Companion.IsActive && role == Role.Companion));
        public Task<IReadOnlyList<RecordGrant>> FindActiveGrantsAsync(long recordId, long accountId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<RecordGrant>>(Grants.Where(g => g.HealthRecordId == recordId && g.AccountId == accountId && g.State == GrantState.Active).ToList());
        public Task<Session?> FindSessionAsync(long accountId, string tokenHash, CancellationToken ct) =>
            Task.FromResult(Session.AccountId == accountId && Session.TokenHash == tokenHash ? Session : null);
        public void AddAccount(Account account) { account.Id = 50; CreatedAccounts.Add(account); }
        public void AddRole(RoleAssignment role) => CreatedRoles.Add(role);
        public void AddGrant(RecordGrant grant) => Grants.Add(grant);
        public Task<CommandReceipt?> FindReceiptAsync(long actorId, Guid commandId, CancellationToken ct) =>
            Task.FromResult(receipts.SingleOrDefault(r => r.ActorAccountId == actorId && r.CommandId == commandId));
        public void AddReceipt(CommandReceipt receipt) => receipts.Add(receipt);
        public void AddAudit(AuditEvent audit) => Audits.Add(audit);
        public void AddOutbox(OutboxMessage message) { }
        public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct) => action(ct);
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
