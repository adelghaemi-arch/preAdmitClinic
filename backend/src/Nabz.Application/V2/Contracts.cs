/*
 File: backend/src/Nabz.Application/V2/Contracts.cs
 Description: DTOs and use-case ports for identity, authorization and episode workflow
 Parent Dependencies: Nabz.Application, Nabz.Domain
 */
using Nabz.Domain.V2;

namespace Nabz.Application.V2;

public sealed record Actor(long AccountId, long PersonId, IReadOnlySet<Role> Roles);
public sealed record RecordDto(Guid RecordId, Guid PersonId, string FirstName, string LastName);
public sealed record EpisodeDto(Guid EpisodeId, Guid RecordId, EpisodeState State, long PathwayVersionId);
public sealed record ImportRow(string? NationalId, string? Mobile, string? FirstName, string? LastName, string? BirthDate, string? Gender, string? PersonnelCode);
public sealed record ImportRowResult(int Row, string Status, string? Code, Guid? RecordId, Guid? EpisodeId);
public sealed record StartProcessCommand(Guid CommandId, Guid EpisodeId, long DefinitionVersionId, Guid? ParentId);
public sealed record ProcessDto(Guid ProcessId, Guid EpisodeId, ProcessKind Kind, ExecutionState State, bool IsActive);
public sealed record TransitionProcessCommand(Guid CommandId, Guid ProcessId, string ExpectedVersion, ExecutionState Next, string Reason);
public sealed record CommandResult<T>(T Value, bool IsReplay);
public sealed record ObservationCommand(Guid CommandId, Guid RecordId, Guid? EpisodeId, long ConceptId, string? RawValue, decimal? NumericValue, string? ValueCode, string? Unit, string? Method, string? Specimen, DateTimeOffset? OccurredAt, EntryState State);
public sealed record ObservationDto(long ObservationId, long EntryVersionId, int Revision, EntryState State);
public sealed record CorrectObservationCommand(Guid CommandId, long ObservationId, long ExpectedLatestVersionId, string? RawValue, decimal? NumericValue, string? ValueCode, string? Unit, string? Method, string? Specimen, DateTimeOffset? OccurredAt, string Reason);

public interface IAccessService
{
    Task<Actor?> ResolveSessionAsync(string token, CancellationToken ct);
    Task<bool> CanAccessRecordAsync(Actor actor, long recordId, RecordScope scope, CancellationToken ct);
    Task RequireRecordAsync(Actor actor, long recordId, RecordScope scope, CancellationToken ct);
}
public interface IIdentityCareService
{
    Task<RecordDto> GetRecordAsync(Actor actor, Guid publicRecordId, CancellationToken ct);
    Task<IReadOnlyList<ImportRowResult>> ImportMembersAsync(Actor actor, long contractId, IReadOnlyList<ImportRow> rows, CancellationToken ct);
}
public interface IWorkflowService
{
    Task<CommandResult<ProcessDto>> StartAsync(Actor actor, StartProcessCommand command, CancellationToken ct);
}
public interface IClinicalRecordService
{
    Task<CommandResult<ObservationDto>> RecordAsync(Actor actor, ObservationCommand command, CancellationToken ct);
    Task<CommandResult<ObservationDto>> CorrectAsync(Actor actor, CorrectObservationCommand command, CancellationToken ct);
}

// Repository contracts are use-case specific; neither API nor the application sees EF IQueryable.
public interface IAccessRepository
{
    Task<Actor?> FindActorByTokenHashAsync(string tokenHash, DateTimeOffset now, CancellationToken ct);
    Task<long?> GetRecordPersonIdAsync(long recordId, CancellationToken ct);
    // Grant scope and clinical responsibility are independently authorized.
    Task<bool> HasActiveClinicalResponsibilityAsync(long accountId, long recordId, DateTimeOffset now, CancellationToken ct) => Task.FromResult(false);
    Task<RecordScope> GetGrantedScopesAsync(long accountId, long recordId, DateTimeOffset now, CancellationToken ct);
}
public interface ICareRepository
{
    Task<Person?> FindPersonAsync(string nationalId, CancellationToken ct);
    Task<HealthRecord?> FindRecordByPersonAsync(long personId, CancellationToken ct);
    Task<HealthRecord?> FindRecordAsync(Guid publicId, CancellationToken ct);
    Task<Person?> GetPersonAsync(long id, CancellationToken ct);
    Task<Contract?> GetContractAsync(long id, CancellationToken ct);
    Task<ContractMember?> FindMembershipAsync(long contractId, long personId, CancellationToken ct);
    Task<CareEpisode?> FindEpisodeAsync(Guid publicId, CancellationToken ct);
    Task<CareEpisode?> FindMembershipEpisodeAsync(long memberId, CancellationToken ct);
    Task<long?> GetFallbackPhysicianAsync(CancellationToken ct);
    Task<bool> IsActivePhysicianAsync(long accountId, DateTimeOffset now, CancellationToken ct);
    Task<ProcessDefinitionVersion?> FindProcessVersionAsync(long id, CancellationToken ct);
    Task<ProcessKind?> GetProcessKindAsync(long definitionId, CancellationToken ct);
    Task<bool> IsProcessInPathwayAsync(long pathwayVersionId, long definitionVersionId, CancellationToken ct);
    Task<ProcessInstance?> FindProcessAsync(Guid publicId, CancellationToken ct);
    Task<bool> HasActiveProcessAsync(long personId, bool child, CancellationToken ct);
    Task<Observation?> FindObservationAsync(long id, CancellationToken ct);
    Task<RecordEntry?> FindEntryAsync(long id, CancellationToken ct);
    Task<EntryVersion?> GetLatestEntryVersionAsync(long entryId, CancellationToken ct);
    Task<bool> ConceptExistsAsync(long conceptId, CancellationToken ct);
    void AddPerson(Person value);
    void AddRecord(HealthRecord value);
    void AddMember(ContractMember value);
    void AddEpisode(CareEpisode value);
    void AddDuplicateCase(DuplicateCase value);
    void AddProcess(ProcessInstance value);
    void AddWorkflowEvent(WorkflowEvent value);
    void AddEntry(RecordEntry value);
    void AddObservation(Observation value);
    void AddEntryVersion(EntryVersion value);
    void AddEntryDecision(EntryDecision value);
}
public interface ICommandRepository
{
    Task<CommandReceipt?> FindReceiptAsync(long actorId, Guid commandId, CancellationToken ct);
    void AddReceipt(CommandReceipt receipt);
    void AddAudit(AuditEvent audit);
    void AddOutbox(OutboxMessage message);
}
public interface IV2UnitOfWork
{
    Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}

public sealed class AccessDeniedException : Exception { public AccessDeniedException() : base("access_denied") { } }
public sealed class ResourceNotFoundException : Exception { public ResourceNotFoundException() : base("resource_not_found") { } }
public sealed class ConflictException(string code) : Exception(code) { public string Code { get; } = code; }
