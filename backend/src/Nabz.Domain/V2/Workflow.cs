/*
 File: backend/src/Nabz.Domain/V2/Workflow.cs
 Description: Independent appointment, attendance, planned steps and workflow executions
 Parent Dependencies: Nabz.Domain
 */
namespace Nabz.Domain.V2;

public enum ProcessKind { PreAdmission, Clinics }
public enum ExecutionState { Running, Blocked, Deferred, Completed, Cancelled }
public enum AttemptState { Waiting, CheckedIn, Called, InProgress, Deferred, Completed, NoShow, Cancelled }
public enum StepDisposition { Outstanding, Fulfilled, Waived }
public enum AppointmentState { Booked, Cancelled, NoShow, Attended }

public sealed class Appointment : Entity
{
    public long EpisodeId { get; set; }
    public long? UnitId { get; set; }
    public long? ServiceId { get; set; }
    public long? PhysicianAccountId { get; set; }
    public DateTimeOffset ScheduledAt { get; set; }
    public AppointmentState State { get; set; }
    public string? DispositionReason { get; set; }
    public byte[] Version { get; set; } = [];
}
public sealed class AttendanceEvent : Entity { public long EpisodeId { get; set; } public long? AppointmentId { get; set; } public long ActorAccountId { get; set; } public DateTimeOffset OccurredAt { get; set; } public bool IsExit { get; set; } }
public sealed class InternalAdmission : Entity { public long EpisodeId { get; set; } public DateTimeOffset AdmittedAt { get; set; } public long ActorAccountId { get; set; } }
public sealed class ProcessDefinition : Entity { public string Code { get; set; } = ""; public ProcessKind Kind { get; set; } }
public sealed class ProcessDefinitionVersion : Entity { public long DefinitionId { get; set; } public int Revision { get; set; } public DateTimeOffset? PublishedAt { get; set; } }
public sealed class PathwayProcess : Entity { public long PathwayVersionId { get; set; } public long ProcessDefinitionVersionId { get; set; } }
public sealed class PlannedStep : Entity { public long ProcessDefinitionVersionId { get; set; } public long ServiceId { get; set; } public long? StationId { get; set; } public int SortOrder { get; set; } public bool Required { get; set; } }
public sealed class StepDependency : Entity { public long StepId { get; set; } public long DependsOnStepId { get; set; } }
public sealed class EpisodeStep : Entity { public long EpisodeId { get; set; } public long? PlannedStepId { get; set; } public long ServiceId { get; set; } public StepDisposition Disposition { get; set; } public string? Reason { get; set; } }

public sealed class ProcessInstance : Entity
{
    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long PersonId { get; set; }
    public long EpisodeId { get; set; }
    public long DefinitionVersionId { get; set; }
    public long? ParentId { get; set; }
    public ProcessKind Kind { get; set; }
    public ExecutionState State { get; private set; } = ExecutionState.Running;
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset? EndedAt { get; private set; }
    public byte[] Version { get; set; } = [];

    public void End(ExecutionState next, DateTimeOffset now)
    {
        // تعویق جایگاه فعال را آزاد می‌کند؛ blocked هنوز فعال است.
        if (!IsActive || next is ExecutionState.Running or ExecutionState.Blocked)
            throw new DomainRuleException("invalid_process_transition");
        State = next; IsActive = false; EndedAt = now;
    }
}

public sealed class StepAttempt : Entity
{
    public long PersonId { get; set; }
    public long ProcessInstanceId { get; set; }
    public long EpisodeStepId { get; set; }
    public long? StationId { get; set; }
    public AttemptState State { get; private set; } = AttemptState.Waiting;
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset? EndedAt { get; private set; }
    public byte[] Version { get; set; } = [];

    public void Transition(AttemptState next, DateTimeOffset now)
    {
        if (!IsActive) throw new DomainRuleException("attempt_already_dispositioned");
        var allowed = next switch
        {
            AttemptState.CheckedIn => State == AttemptState.Waiting,
            AttemptState.Called => State is AttemptState.Waiting or AttemptState.CheckedIn,
            AttemptState.InProgress => State is AttemptState.Waiting or AttemptState.CheckedIn or AttemptState.Called,
            AttemptState.Completed => State == AttemptState.InProgress,
            AttemptState.Deferred or AttemptState.Cancelled or AttemptState.NoShow => true,
            _ => false
        };
        if (!allowed) throw new DomainRuleException("invalid_attempt_transition");
        State = next;
        IsActive = next is AttemptState.Waiting or AttemptState.CheckedIn or AttemptState.Called or AttemptState.InProgress;
        if (!IsActive) EndedAt = now;
        // پایان تلاش به معنای انجام یا تأیید خدمت نیست؛ EpisodeStep را تغییر نمی‌دهیم.
    }
}

public sealed class WorkflowEvent : Entity { public long ProcessInstanceId { get; set; } public long? StepAttemptId { get; set; } public long ActorAccountId { get; set; } public string EventType { get; set; } = ""; public string? Reason { get; set; } public DateTimeOffset OccurredAt { get; set; } }

public sealed class DomainRuleException(string code) : Exception(code) { public string Code { get; } = code; }
