/*
 File: backend/src/Nabz.Infrastructure/V2/AccountAccessService.cs
 Description: Authoritative account provisioning and reversible companion consent
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using System.Security.Cryptography;
using System.Text;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Infrastructure.V2;

public sealed class AccountAccessService(IAccountAccessRepository repository, ICommandRepository commands,
    IV2UnitOfWork uow, CommandExecution execution, TimeProvider clock) : IAccountAccessService
{
    public const RecordScope CompanionScopes = RecordScope.Profile | RecordScope.Appointment | RecordScope.Form |
        RecordScope.Journey | RecordScope.Result | RecordScope.Report | RecordScope.FollowUp | RecordScope.File;

    public async Task<CommandResult<AccountDto>> ProvisionAsync(Actor actor, ProvisionAccountCommand command, CancellationToken ct)
    {
        if (!actor.Roles.Contains(Role.HospitalAdmin)) throw new AccessDeniedException();
        // نقش ممتاز محصول و ناظر قرارداد از این مسیر سراسری قابل ساخت نیستند.
        if (command.InitialRole is not (Role.Owner or Role.Companion or Role.Clinician or Role.Reception or Role.UnitOperator))
            throw new DomainRuleException("unsupported_initial_role");
        return await execution.RunAsync(actor, command.CommandId, "provision_account", command, async token =>
        {
            if (!await repository.HasActiveRoleAsync(actor.AccountId, Role.HospitalAdmin, clock.GetUtcNow(), token))
                throw new AccessDeniedException();
            var person = await repository.FindPersonAsync(command.PersonId, token) ?? throw new ResourceNotFoundException();
            if (person.MergedIntoPersonId is not null) throw new DomainRuleException("person_merged");
            if (await repository.FindActiveAccountForPersonAsync(person.Id, token) is not null)
                throw new ConflictException("active_account_exists");
            var account = new Account { PersonId = person.Id, IsActive = true };
            repository.AddAccount(account);
            await uow.SaveAsync(token);
            repository.AddRole(new RoleAssignment { AccountId = account.Id, Role = command.InitialRole });
            commands.AddAudit(new AuditEvent { ActorAccountId = actor.AccountId, Action = "account_provisioned", Reason = $"account:{account.Id};role:{command.InitialRole}", CorrelationId = command.CommandId });
            return new AccountDto(account.PublicId, person.PublicId, command.InitialRole);
        }, ct);
    }

    private async Task<HealthRecord> RequireOwnedRecordAsync(Actor actor, Guid publicId, CancellationToken ct)
    {
        // مجوز همراه فقط به اراده مالک همان پرونده ایجاد یا لغو می‌شود.
        if (!actor.Roles.Contains(Role.Owner)) throw new AccessDeniedException();
        var record = await repository.FindRecordAsync(publicId, ct);
        if (record is null || record.PersonId != actor.PersonId) throw new AccessDeniedException();
        return record;
    }

    public async Task<CommandResult<CompanionConsentDto>> GrantAsync(Actor actor, GrantCompanionCommand command, CancellationToken ct)
    {
        if (command.Scopes == RecordScope.None || (command.Scopes & ~CompanionScopes) != 0)
            throw new DomainRuleException("invalid_companion_scopes");
        if (command.ValidUntil is { } expiry && expiry <= clock.GetUtcNow())
            throw new DomainRuleException("grant_expiry_invalid");
        await RequireOwnedRecordAsync(actor, command.RecordId, ct);
        return await execution.RunAsync(actor, command.CommandId, "grant_companion", command, async token =>
        {
            var record = await RequireOwnedRecordAsync(actor, command.RecordId, token);
            var now = clock.GetUtcNow();
            if (!await repository.HasActiveRoleAsync(actor.AccountId, Role.Owner, now, token)) throw new AccessDeniedException();
            if (command.ValidUntil is { } until && until <= now) throw new DomainRuleException("grant_expiry_invalid");
            var companion = await repository.FindActiveAccountAsync(command.CompanionAccountId, token);
            if (companion is null || companion.PersonId == actor.PersonId ||
                !await repository.HasActiveRoleAsync(companion.Id, Role.Companion, now, token))
                throw new DomainRuleException("companion_not_eligible");
            // رضایت تازه جایگزین رضایت قبلی است، اما تاریخچه قبلی حذف نمی‌شود.
            foreach (var old in await repository.FindActiveGrantsAsync(record.Id, companion.Id, token))
            {
                old.State = GrantState.Revoked;
                old.RevokedAt = now;
            }
            repository.AddGrant(new RecordGrant { AccountId = companion.Id, HealthRecordId = record.Id,
                Scopes = command.Scopes, State = GrantState.Active, ApprovedByAccountId = actor.AccountId, ValidUntil = command.ValidUntil });
            commands.AddAudit(new AuditEvent { ActorAccountId = actor.AccountId, HealthRecordId = record.Id,
                Action = "companion_consent_granted", Reason = $"account:{companion.Id};scopes:{command.Scopes}", CorrelationId = command.CommandId });
            return new CompanionConsentDto(record.PublicId, companion.PublicId, command.Scopes, command.ValidUntil, true);
        }, ct);
    }

    public async Task<CommandResult<CompanionConsentDto>> RevokeAsync(Actor actor, RevokeCompanionCommand command, CancellationToken ct)
    {
        await RequireOwnedRecordAsync(actor, command.RecordId, ct);
        return await execution.RunAsync(actor, command.CommandId, "revoke_companion", command, async token =>
        {
            var record = await RequireOwnedRecordAsync(actor, command.RecordId, token);
            var now = clock.GetUtcNow();
            if (!await repository.HasActiveRoleAsync(actor.AccountId, Role.Owner, now, token)) throw new AccessDeniedException();
            var companion = await repository.FindAccountAsync(command.CompanionAccountId, token);
            if (companion is not null)
            {
                foreach (var grant in await repository.FindActiveGrantsAsync(record.Id, companion.Id, token))
                {
                    grant.State = GrantState.Revoked;
                    grant.RevokedAt = now;
                }
            }
            commands.AddAudit(new AuditEvent { ActorAccountId = actor.AccountId, HealthRecordId = record.Id,
                Action = "companion_consent_revoked", Reason = companion is null ? "account_not_found" : $"account:{companion.Id}", CorrelationId = command.CommandId });
            return new CompanionConsentDto(record.PublicId, command.CompanionAccountId, RecordScope.None, null, false);
        }, ct);
    }

    public async Task LogoutAsync(Actor actor, string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 512) throw new AccessDeniedException();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        await uow.ExecuteAsync(async cancel =>
        {
            var session = await repository.FindSessionAsync(actor.AccountId, hash, cancel);
            if (session is null) throw new AccessDeniedException();
            if (session.RevokedAt is null)
            {
                session.RevokedAt = clock.GetUtcNow();
                commands.AddAudit(new AuditEvent { ActorAccountId = actor.AccountId, Action = "session_revoked", Reason = $"session:{session.Id}", CorrelationId = Guid.NewGuid() });
            }
            return true;
        }, ct);
    }
}
