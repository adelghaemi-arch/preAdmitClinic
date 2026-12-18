/*
 File: backend/src/Nabz.Infrastructure/V2/WorkflowService.cs
 Description: Transactional process start with authoritative record access and active-slot enforcement
 Parent Dependencies: Nabz.Infrastructure, Nabz.Application, Nabz.Domain
 */
using System.Text.Json;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Infrastructure.V2;

public sealed class WorkflowService(ICareRepository care, IAccessRepository accessRepository, IAccessService access, ICommandRepository commands, IV2UnitOfWork uow, CommandExecution execution, TimeProvider clock) : IWorkflowService
{
    public async Task<CommandResult<ProcessDto>> StartAsync(Actor actor, StartProcessCommand command, CancellationToken ct)
    {
        var ep = await care.FindEpisodeAsync(command.EpisodeId, ct) ?? throw new ResourceNotFoundException();
        // بازپخش فرمان نیز باید مجوز فعلی را دوباره بررسی کند.
        await access.RequireRecordAsync(actor, ep.HealthRecordId, RecordScope.Journey, ct);
        return await execution.RunAsync(actor, command.CommandId, "start_process", command, async token =>
        {
            var episode = await care.FindEpisodeAsync(command.EpisodeId, token) ?? throw new ResourceNotFoundException();
            await access.RequireRecordAsync(actor, episode.HealthRecordId, RecordScope.Journey, token);
            if (episode.State == EpisodeState.Dispositioned) throw new DomainRuleException("episode_closed");
            var personId = await accessRepository.GetRecordPersonIdAsync(episode.HealthRecordId, token) ?? throw new ResourceNotFoundException();
            var definition = await care.FindProcessVersionAsync(command.DefinitionVersionId, token) ?? throw new ResourceNotFoundException();
            if (definition.PublishedAt is null || !await care.IsProcessInPathwayAsync(episode.PathwayVersionId, definition.Id, token)) throw new DomainRuleException("process_not_assigned");
            var kind = await care.GetProcessKindAsync(definition.DefinitionId, token) ?? throw new ResourceNotFoundException();
            var staff = actor.Roles.Overlaps([Role.Reception, Role.Clinician, Role.UnitOperator]);
            var selfPreAdmission = kind == ProcessKind.PreAdmission && actor.PersonId == personId && actor.Roles.Contains(Role.Owner);
            if (!staff && !selfPreAdmission) throw new AccessDeniedException();
            long? parentId = null;
            if (command.ParentId is Guid parentPublicId)
            {
                var parent = await care.FindProcessAsync(parentPublicId, token) ?? throw new ResourceNotFoundException();
                if (!parent.IsActive || parent.ParentId is not null || parent.PersonId != personId || parent.EpisodeId != episode.Id) throw new DomainRuleException("invalid_parent_process");
                parentId = parent.Id;
            }
            if (await care.HasActiveProcessAsync(personId, parentId.HasValue, token)) throw new ConflictException("active_process_exists");
            var instance = new ProcessInstance { PersonId = personId, EpisodeId = episode.Id, ParentId = parentId, DefinitionVersionId = definition.Id, Kind = kind };
            care.AddProcess(instance);
            if (episode.State == EpisodeState.NotStarted) { episode.State = EpisodeState.Current; episode.StartedAt = clock.GetUtcNow(); }
            await uow.SaveAsync(token);
            care.AddWorkflowEvent(new() { ProcessInstanceId = instance.Id, ActorAccountId = actor.AccountId, EventType = "ProcessStarted", OccurredAt = clock.GetUtcNow() });
            commands.AddAudit(new() { ActorAccountId = actor.AccountId, HealthRecordId = episode.HealthRecordId, Action = "process_started", CorrelationId = command.CommandId });
            commands.AddOutbox(new() { Kind = "ProcessStarted", PayloadJson = JsonSerializer.Serialize(new { instance.Id }), Priority = 10 });
            return new ProcessDto(instance.PublicId, episode.PublicId, kind, instance.State, instance.IsActive);
        }, ct);
    }
}
