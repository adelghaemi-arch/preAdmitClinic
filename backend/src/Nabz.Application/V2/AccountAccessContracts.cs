/*
 File: backend/src/Nabz.Application/V2/AccountAccessContracts.cs
 Description: Account provisioning, companion consent and authoritative session revocation ports
 Parent Dependencies: Nabz.Domain
*/
using Nabz.Domain.V2;

namespace Nabz.Application.V2;

public sealed record ProvisionAccountCommand(Guid CommandId, Guid PersonId, Role InitialRole);
public sealed record AccountDto(Guid AccountId, Guid PersonId, Role InitialRole);
public sealed record GrantCompanionCommand(Guid CommandId, Guid RecordId, Guid CompanionAccountId, RecordScope Scopes, DateTimeOffset? ValidUntil);
public sealed record RevokeCompanionCommand(Guid CommandId, Guid RecordId, Guid CompanionAccountId);
public sealed record CompanionConsentDto(Guid RecordId, Guid CompanionAccountId, RecordScope Scopes, DateTimeOffset? ValidUntil, bool Active);

public interface IAccountAccessService
{
    Task<CommandResult<AccountDto>> ProvisionAsync(Actor actor, ProvisionAccountCommand command, CancellationToken ct);
    Task<CommandResult<CompanionConsentDto>> GrantAsync(Actor actor, GrantCompanionCommand command, CancellationToken ct);
    Task<CommandResult<CompanionConsentDto>> RevokeAsync(Actor actor, RevokeCompanionCommand command, CancellationToken ct);
    Task LogoutAsync(Actor actor, string token, CancellationToken ct);
}

public interface IAccountAccessRepository
{
    Task<Person?> FindPersonAsync(Guid id, CancellationToken ct);
    Task<Account?> FindActiveAccountForPersonAsync(long personId, CancellationToken ct);
    Task<Account?> FindAccountAsync(Guid id, CancellationToken ct);
    Task<Account?> FindActiveAccountAsync(Guid id, CancellationToken ct);
    Task<HealthRecord?> FindRecordAsync(Guid id, CancellationToken ct);
    Task<bool> HasActiveRoleAsync(long accountId, Role role, DateTimeOffset now, CancellationToken ct);
    Task<IReadOnlyList<RecordGrant>> FindActiveGrantsAsync(long recordId, long accountId, CancellationToken ct);
    Task<Session?> FindSessionAsync(long accountId, string tokenHash, CancellationToken ct);
    void AddAccount(Account account);
    void AddRole(RoleAssignment role);
    void AddGrant(RecordGrant grant);
}
