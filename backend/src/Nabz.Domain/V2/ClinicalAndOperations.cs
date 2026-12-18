/*
 File: backend/src/Nabz.Domain/V2/ClinicalAndOperations.cs
 Description: Versioned clinical record, integrations, reports, responsibilities and durable events
 Parent Dependencies: Nabz.Domain
 */
namespace Nabz.Domain.V2;

public enum EntryState { Draft, Abandoned, Verified, Superseded, EnteredInError }
public enum ReusePolicy { LatestWithConfirmation, SameContext, IndependentMeasurement, IndependentForm }
public enum ResultState { Expected, Received, Partial, Unmapped, Verified, Waived }
public enum ReportState { Draft, Issued, Superseded, Revoked }
public enum FollowUpState { Open, Accepted, Waiting, Done, Cancelled }

public sealed class Concept : Entity { public string Key { get; set; } = ""; public string Title { get; set; } = ""; }
public sealed class ConceptCoding : Entity { public long ConceptId { get; set; } public string System { get; set; } = ""; public string Code { get; set; } = ""; }
public sealed class FormDefinition : Entity { public string Code { get; set; } = ""; public string Title { get; set; } = ""; }
public sealed class FormVersion : Entity { public long DefinitionId { get; set; } public int Revision { get; set; } public DateTimeOffset? PublishedAt { get; set; } }
public sealed class FormItem : Entity { public long FormVersionId { get; set; } public string Code { get; set; } = ""; public long? ConceptId { get; set; } public string SectionCode { get; set; } = ""; public bool Required { get; set; } public string? VisibilityRuleJson { get; set; } public ReusePolicy ReusePolicy { get; set; } }
public sealed class StepForm : Entity { public long PlannedStepId { get; set; } public long FormVersionId { get; set; } }
public sealed class FormResponse : Entity { public long HealthRecordId { get; set; } public long? EpisodeId { get; set; } public long FormVersionId { get; set; } public long ActorAccountId { get; set; } public byte[] Version { get; set; } = []; }
public sealed class FormResponseVersion : Entity { public long ResponseId { get; set; } public int Revision { get; set; } public EntryState State { get; set; } public long ActorAccountId { get; set; } public DateTimeOffset RecordedAt { get; set; } }
public sealed class FormAnswer : Entity { public long ResponseVersionId { get; set; } public long FormItemId { get; set; } public string? ValueCode { get; set; } public string? ValueRaw { get; set; } public long? EntryVersionId { get; set; } }

public sealed class RecordEntry : Entity { public long HealthRecordId { get; set; } public long? EpisodeId { get; set; } public byte[] Version { get; set; } = []; }
public sealed class Observation : Entity { public long RecordEntryId { get; set; } public long ConceptId { get; set; } }

public sealed class EntryVersion : Entity
{
    public long RecordEntryId { get; set; }
    public int Revision { get; set; }
    public EntryState State { get; set; }
    public string? RawValue { get; set; }
    public decimal? NumericValue { get; set; }
    public string? ValueCode { get; set; }
    public string? Unit { get; set; }
    public string? Method { get; set; }
    public string? Specimen { get; set; }
    public string Source { get; set; } = "";
    public long ActorAccountId { get; set; }
    public DateTimeOffset? OccurredAt { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public DateTimeOffset? ReceivedAt { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
}
public sealed class EntryDecision : Entity { public long EntryVersionId { get; set; } public long ActorAccountId { get; set; } public string Decision { get; set; } = ""; public string Reason { get; set; } = ""; }
public sealed class PriorUse : Entity { public long EntryVersionId { get; set; } public long ResponseVersionId { get; set; } public long ActorAccountId { get; set; } public DateTimeOffset ConfirmedAt { get; set; } }

public sealed class ExternalSource : Entity { public string StableKey { get; set; } = ""; public string Title { get; set; } = ""; }
public sealed class ExternalConnection : Entity { public long SourceId { get; set; } public string SecretReference { get; set; } = ""; public string Driver { get; set; } = ""; }
public sealed class ExternalDataset : Entity { public long ConnectionId { get; set; } public string StableKey { get; set; } = ""; public string Identifier { get; set; } = ""; public string? Watermark { get; set; } }
public sealed class ExternalIdentity : Entity { public long SourceId { get; set; } public string EntityKind { get; set; } = ""; public string ExternalKey { get; set; } = ""; public long? MatchedPersonId { get; set; } }
public sealed class ExternalAdmission : Entity { public long ExternalIdentityId { get; set; } public long? PersonId { get; set; } public DateTimeOffset? OccurredAt { get; set; } }
public sealed class ExternalAdmissionLink : Entity { public long ExternalAdmissionId { get; set; } public long InternalAdmissionId { get; set; } public long ActorAccountId { get; set; } }
public sealed class MappingVersion : Entity { public long DatasetId { get; set; } public int Revision { get; set; } public string DefinitionJson { get; set; } = "{}"; }
public sealed class RawImport : Entity { public long DatasetId { get; set; } public long ExternalIdentityId { get; set; } public long? MappingVersionId { get; set; } public string ContentHash { get; set; } = ""; public string RawJson { get; set; } = "{}"; public DateTimeOffset ReceivedAt { get; set; } }
public sealed class ExpectedResult : Entity { public long EpisodeId { get; set; } public long? ServiceId { get; set; } public ResultState State { get; set; } public long? EntryVersionId { get; set; } public string? WaiverReason { get; set; } public byte[] Version { get; set; } = []; }

public sealed class ReportTemplateVersion : Entity { public string Code { get; set; } = ""; public int Revision { get; set; } public string DefinitionJson { get; set; } = "{}"; }
public sealed class ReportVersion : Entity { public Guid PublicId { get; set; } = Guid.NewGuid(); public long HealthRecordId { get; set; } public long? EpisodeId { get; set; } public long? PreviousReportVersionId { get; set; } public long TemplateVersionId { get; set; } public long PhysicianAccountId { get; set; } public ReportState State { get; set; } public string SnapshotJson { get; set; } = "{}"; public DateTimeOffset? IssuedAt { get; set; } }
public sealed class ReportItem : Entity { public long ReportVersionId { get; set; } public long EntryVersionId { get; set; } }
public sealed class Publication : Entity { public long? ReportVersionId { get; set; } public long? EntryVersionId { get; set; } public long ActorAccountId { get; set; } public DateTimeOffset PublishedAt { get; set; } public DateTimeOffset? RevokedAt { get; set; } }
public sealed class ReportDelivery : Entity { public long ReportVersionId { get; set; } public string Channel { get; set; } = ""; public string State { get; set; } = "Pending"; public DateTimeOffset? DeliveredAt { get; set; } }
public sealed class FollowUp : Entity { public long HealthRecordId { get; set; } public long? EpisodeId { get; set; } public long ResponsibleAccountId { get; set; } public DateTimeOffset DueAt { get; set; } public FollowUpState State { get; set; } public byte[] Version { get; set; } = []; }
public sealed class FollowUpEvent : Entity { public long FollowUpId { get; set; } public long ActorAccountId { get; set; } public string Kind { get; set; } = ""; public string? EvidenceReference { get; set; } public string? Reason { get; set; } }
public sealed class ResponsibilityAssignment : Entity { public long AccountId { get; set; } public long? EpisodeId { get; set; } public long? FollowUpId { get; set; } public long? ReportVersionId { get; set; } public DateTimeOffset? ReleasedAt { get; set; } }

public sealed class CommandReceipt : Entity { public Guid CommandId { get; set; } public long ActorAccountId { get; set; } public string Operation { get; set; } = ""; public string RequestHash { get; set; } = ""; public string ResultJson { get; set; } = "{}"; }
public sealed class AuditEvent : Entity { public long ActorAccountId { get; set; } public long? HealthRecordId { get; set; } public string Action { get; set; } = ""; public string? Reason { get; set; } public Guid CorrelationId { get; set; } }
public sealed class OutboxMessage : Entity { public Guid EventId { get; set; } = Guid.NewGuid(); public string Kind { get; set; } = ""; public string PayloadJson { get; set; } = "{}"; public int Priority { get; set; } public int Attempts { get; set; } public DateTimeOffset AvailableAt { get; set; } = DateTimeOffset.UtcNow; public DateTimeOffset? CompletedAt { get; set; } public DateTimeOffset? DeadLetteredAt { get; set; } }
