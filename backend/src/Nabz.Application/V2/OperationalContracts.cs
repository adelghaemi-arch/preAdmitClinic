/*
 File: backend/src/Nabz.Application/V2/OperationalContracts.cs
 Description: Internal admission and process disposition contracts
 Parent Dependencies: Nabz.Domain
*/
using Nabz.Domain.V2;
namespace Nabz.Application.V2;

public sealed record AdmitEpisodeCommand(Guid CommandId, Guid EpisodeId);
public sealed record InternalAdmissionDto(long AdmissionId, Guid EpisodeId, DateTimeOffset AdmittedAt);
public sealed record EndProcessCommand(Guid CommandId, Guid ProcessId, ExecutionState State, string Reason);
public interface IOperationsService
{
    Task<CommandResult<InternalAdmissionDto>> AdmitAsync(Actor actor, AdmitEpisodeCommand command, CancellationToken ct);
    Task<CommandResult<ProcessDto>> EndProcessAsync(Actor actor, EndProcessCommand command, CancellationToken ct);
}
public interface IOperationsRepository
{
    Task<CareEpisode?> FindEpisodeAsync(Guid id, CancellationToken ct);
    Task<CareEpisode?> FindEpisodeAsync(long id, CancellationToken ct);
    Task<ProcessInstance?> FindProcessAsync(Guid id, CancellationToken ct);
    Task<bool> HasActiveChildrenAsync(long id, CancellationToken ct);
    Task<bool> HasActiveAttemptsAsync(long id, CancellationToken ct);
    void AddAdmission(InternalAdmission admission);
    void AddWorkflowEvent(WorkflowEvent item);
}
