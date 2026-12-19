/*
 File: backend/src/Nabz.Infrastructure/V2/OperationsService.cs
 Description: Transactional internal admissions and process disposition
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using System.Text.Json;
using Nabz.Application.V2;
using Nabz.Domain.V2;
namespace Nabz.Infrastructure.V2;
public sealed class OperationsService(IOperationsRepository repository, IAccountAccessRepository accounts,
    IAccessService access, ICommandRepository commands, IV2UnitOfWork uow, CommandExecution execution, TimeProvider clock) : IOperationsService
{
    private async Task RequireStaffAsync(Actor actor, CancellationToken ct)
    {
        foreach (var role in new[] { Role.Reception, Role.Clinician, Role.UnitOperator })
            if (actor.Roles.Contains(role) && await accounts.HasActiveRoleAsync(actor.AccountId, role, clock.GetUtcNow(), ct)) return;
        throw new AccessDeniedException();
    }
    private async Task RequireReceptionAsync(Actor actor, CancellationToken ct)
    {
        if (!actor.Roles.Contains(Role.Reception) ||
            !await accounts.HasActiveRoleAsync(actor.AccountId, Role.Reception, clock.GetUtcNow(), ct)) throw new AccessDeniedException();
    }
    public async Task<CommandResult<InternalAdmissionDto>> AdmitAsync(Actor actor, AdmitEpisodeCommand command, CancellationToken ct)
    {
        await RequireReceptionAsync(actor, ct);
        return await execution.RunAsync(actor, command.CommandId, "internal_admission", command, async token =>
        {
            await RequireReceptionAsync(actor, token);
            var ep = await repository.FindEpisodeAsync(command.EpisodeId, token) ?? throw new ResourceNotFoundException();
            if (ep.State == EpisodeState.Dispositioned) throw new DomainRuleException("episode_closed");
            var item = new InternalAdmission { EpisodeId = ep.Id, ActorAccountId = actor.AccountId, AdmittedAt = clock.GetUtcNow() };
            repository.AddAdmission(item);
            await uow.SaveAsync(token);
            commands.AddAudit(new AuditEvent { ActorAccountId = actor.AccountId, HealthRecordId = ep.HealthRecordId,
                Action = "internal_admission", CorrelationId = command.CommandId });
            commands.AddOutbox(new OutboxMessage { Kind = "InternalAdmissionCreated",
                PayloadJson = JsonSerializer.Serialize(new { AdmissionId = item.Id, EpisodeId = ep.Id }), Priority = 10 });
            return new InternalAdmissionDto(item.Id, ep.PublicId, item.AdmittedAt);
        }, ct);
    }
    public async Task<CommandResult<ProcessDto>> EndProcessAsync(Actor actor, EndProcessCommand command, CancellationToken ct)
    {
        await RequireStaffAsync(actor, ct);
        var process = await repository.FindProcessAsync(command.ProcessId, ct) ?? throw new ResourceNotFoundException();
        var episode = await repository.FindEpisodeAsync(process.EpisodeId, ct) ?? throw new ResourceNotFoundException();
        await access.RequireRecordAsync(actor, episode.HealthRecordId, RecordScope.Journey, ct);
        return await execution.RunAsync(actor, command.CommandId, "end_process", command, async token =>
        {
            await RequireStaffAsync(actor, token);
            var p = await repository.FindProcessAsync(command.ProcessId, token) ?? throw new ResourceNotFoundException();
            var ep = await repository.FindEpisodeAsync(p.EpisodeId, token) ?? throw new ResourceNotFoundException();
            await access.RequireRecordAsync(actor, ep.HealthRecordId, RecordScope.Journey, token);
            var reason = command.Reason?.Trim();
            if (string.IsNullOrEmpty(reason) || reason.Length > 400) throw new DomainRuleException("process_reason_invalid");
            if (command.State is not (ExecutionState.Completed or ExecutionState.Deferred or ExecutionState.Cancelled))
                throw new DomainRuleException("invalid_process_transition");
            // مسئول ابتدا زیرفرایند و تلاش باز را تعیین تکلیف می‌کند؛ پایان فرایند اثبات خدمت نیست.
            if (await repository.HasActiveChildrenAsync(p.Id, token) || await repository.HasActiveAttemptsAsync(p.Id, token))
                throw new ConflictException("process_has_active_work");
            var now = clock.GetUtcNow();
            p.End(command.State, now);
            repository.AddWorkflowEvent(new WorkflowEvent { ProcessInstanceId = p.Id, ActorAccountId = actor.AccountId,
                EventType = "ProcessEnded", Reason = reason, OccurredAt = now });
            commands.AddAudit(new AuditEvent { ActorAccountId = actor.AccountId, HealthRecordId = ep.HealthRecordId,
                Action = "process_ended", Reason = reason, CorrelationId = command.CommandId });
            commands.AddOutbox(new OutboxMessage { Kind = "ProcessEnded",
                PayloadJson = JsonSerializer.Serialize(new { ProcessId = p.Id, State = p.State }), Priority = 10 });
            return new ProcessDto(p.PublicId, ep.PublicId, p.Kind, p.State, p.IsActive);
        }, ct);
    }
}
