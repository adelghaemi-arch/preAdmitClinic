/*
 File: backend/src/Nabz.Domain/V2/IdentityAndCare.cs
 Description: Fresh-schema identity, scoped access, contracts and care episodes
 Parent Dependencies: Nabz.Domain
 */
namespace Nabz.Domain.V2;

public abstract class Entity
{
    public long Id { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public enum Role { ProductAdmin, HospitalAdmin, Clinician, Reception, UnitOperator, Supervisor, Owner, Companion }
[Flags]
public enum RecordScope { None = 0, Profile = 1, Appointment = 2, Form = 4, Journey = 8, Clinical = 16, Result = 32, Report = 64, FollowUp = 128, File = 256 }
public enum EpisodeState { NotStarted, Current, Dispositioned }
public enum GrantState { Pending, Active, Revoked }

public sealed class Person : Entity
{
    public Guid PublicId { get; set; } = Guid.NewGuid();
    public string NationalId { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Mobile { get; set; } = "";
    public DateOnly? BirthDate { get; set; }
    public string? Gender { get; set; }
    public long? MergedIntoPersonId { get; set; }
    public byte[] Version { get; set; } = [];
}

public sealed class HealthRecord : Entity
{
    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long PersonId { get; set; }
}

public sealed class Account : Entity
{
    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long PersonId { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] Version { get; set; } = [];
}

public sealed class RoleAssignment : Entity
{
    public long AccountId { get; set; }
    public Role Role { get; set; }
    public long? ContractId { get; set; }
    public DateTimeOffset? ValidUntil { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}

public sealed class RecordGrant : Entity
{
    public long AccountId { get; set; }
    public long HealthRecordId { get; set; }
    public RecordScope Scopes { get; set; }
    public GrantState State { get; set; }
    public long? ApprovedByAccountId { get; set; }
    public DateTimeOffset? ValidUntil { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}

public sealed class Session : Entity
{
    public long AccountId { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}

public sealed class DuplicateCase : Entity
{
    public long ExistingPersonId { get; set; }
    public string CandidateFingerprint { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTimeOffset? ResolvedAt { get; set; }
    public long? ResolvedByAccountId { get; set; }
}

public sealed class Organization : Entity
{
    public string Title { get; set; } = "";
    public string Code { get; set; } = "";
}

public sealed class Contract : Entity
{
    public long? OrganizationId { get; set; }
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public bool IsActive { get; set; }
    public DateOnly? StartsOn { get; set; }
    public DateOnly? EndsOn { get; set; }
    public long? DefaultPhysicianAccountId { get; set; }
    public long DefaultPathwayVersionId { get; set; }
}

public sealed class ContractMember : Entity
{
    public long ContractId { get; set; }
    public long PersonId { get; set; }
    public string? PersonnelCode { get; set; }
    public long PathwayVersionId { get; set; }
}

public sealed class CareEpisode : Entity
{
    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long HealthRecordId { get; set; }
    public long? ContractMemberId { get; set; }
    public long PathwayVersionId { get; set; }
    public EpisodeState State { get; set; } = EpisodeState.NotStarted;
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? DispositionedAt { get; set; }
    public long ResponsibleAccountId { get; set; }
    public byte[] Version { get; set; } = [];
}

public sealed class HospitalProfile : Entity
{
    public string Name { get; set; } = "";
    public string TimeZoneId { get; set; } = "Asia/Tehran";
    public long FallbackPhysicianAccountId { get; set; }
}

public sealed class Location : Entity
{
    public long? ParentId { get; set; }
    public string Kind { get; set; } = "";
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
}

public enum QueueMode { Direct, Reception, FullQueue }
public sealed class ServiceUnit : Entity { public string Code { get; set; } = ""; public string Title { get; set; } = ""; public QueueMode DefaultQueueMode { get; set; } }
public sealed class Service : Entity { public string Code { get; set; } = ""; public string Title { get; set; } = ""; }
public sealed class Station : Entity { public long UnitId { get; set; } public long? LocationId { get; set; } public string Code { get; set; } = ""; public string Title { get; set; } = ""; public QueueMode? QueueModeOverride { get; set; } }
public sealed class StationService : Entity { public long StationId { get; set; } public long ServiceId { get; set; } }
public sealed class ContractServiceCoverage : Entity { public long ContractId { get; set; } public long ServiceId { get; set; } }
public sealed class PathwayDefinition : Entity { public string Code { get; set; } = ""; public string Title { get; set; } = ""; }
public sealed class PathwayVersion : Entity { public long DefinitionId { get; set; } public int Revision { get; set; } public DateTimeOffset? PublishedAt { get; set; } }
