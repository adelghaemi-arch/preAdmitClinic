/*
 File: backend/src/Nabz.Database.EF.Sql/V2/V2DbContext.cs
 Description: Fresh SQL schema, explicit relationships, uniqueness and active execution constraints
 Parent Dependencies: Nabz.Database.EF.Sql, Nabz.Domain
 */
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nabz.Domain.V2;

namespace Nabz.Database.EF.Sql.V2;

public sealed class V2DbContext(DbContextOptions<V2DbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder m)
    {
        // هر موجودیت جدول مستقل دارد؛ جدول‌های مدل قبلی بخشی از این context نیستند.
        EntityTypeBuilder<T> Table<T>() where T : Entity
        {
            var e = m.Entity<T>();
            e.HasBaseType((Type?)null);
            e.ToTable(typeof(T).Name, "v2");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityColumn();
            return e;
        }
        void Ref<T, P>(string name) where T : class where P : class =>
            m.Entity<T>().HasOne<P>().WithMany().HasForeignKey(name).OnDelete(DeleteBehavior.Restrict);

        var person = Table<Person>();
        person.Property(x => x.NationalId).HasMaxLength(10);
        person.Property(x => x.Mobile).HasMaxLength(20);
        person.HasIndex(x => x.NationalId).IsUnique();
        person.HasIndex(x => x.Mobile);
        person.HasIndex(x => x.PublicId).IsUnique();
        person.Property(x => x.Version).IsRowVersion(); Ref<Person, Person>(nameof(Person.MergedIntoPersonId));
        var record = Table<HealthRecord>(); record.HasIndex(x => x.PersonId).IsUnique(); record.HasIndex(x => x.PublicId).IsUnique(); Ref<HealthRecord, Person>(nameof(HealthRecord.PersonId));
        var account = Table<Account>(); account.HasIndex(x => x.PersonId).IsUnique().HasFilter("[IsActive] = 1"); account.HasIndex(x => x.PublicId).IsUnique(); account.Property(x => x.Version).IsRowVersion(); Ref<Account, Person>(nameof(Account.PersonId));
        var credential = Table<AccountCredential>(); credential.HasIndex(x => x.AccountId).IsUnique(); credential.Property(x => x.Version).IsRowVersion();
        credential.Property(x => x.PasswordSalt).HasMaxLength(32); credential.Property(x => x.PasswordHash).HasMaxLength(64); credential.Property(x => x.ActivationHash).HasMaxLength(64); Ref<AccountCredential, Account>(nameof(AccountCredential.AccountId));
        var challenge = Table<LoginChallenge>(); challenge.HasIndex(x => x.PublicId).IsUnique(); challenge.HasIndex(x => new { x.AccountId, x.CreatedAt }); challenge.Property(x => x.Version).IsRowVersion();
        challenge.Property(x => x.CodeHash).HasMaxLength(64); challenge.Property(x => x.MobileHash).HasMaxLength(64); Ref<LoginChallenge, Account>(nameof(LoginChallenge.AccountId));
        var role = Table<RoleAssignment>(); role.HasIndex(x => new { x.AccountId, x.Role, x.ContractId }); Ref<RoleAssignment, Account>(nameof(RoleAssignment.AccountId)); Ref<RoleAssignment, Contract>(nameof(RoleAssignment.ContractId));
        var grant = Table<RecordGrant>(); grant.HasIndex(x => new { x.AccountId, x.HealthRecordId, x.State }); Ref<RecordGrant, Account>(nameof(RecordGrant.AccountId)); Ref<RecordGrant, Account>(nameof(RecordGrant.ApprovedByAccountId)); Ref<RecordGrant, HealthRecord>(nameof(RecordGrant.HealthRecordId));
        var session = Table<Session>(); session.Property(x => x.TokenHash).HasMaxLength(64); session.HasIndex(x => x.TokenHash).IsUnique(); Ref<Session, Account>(nameof(Session.AccountId));
        Table<DuplicateCase>(); Ref<DuplicateCase, Person>(nameof(DuplicateCase.ExistingPersonId)); Ref<DuplicateCase, Account>(nameof(DuplicateCase.ResolvedByAccountId));

        Table<Organization>().HasIndex(x => x.Code).IsUnique();
        var contract = Table<Contract>(); contract.HasIndex(x => x.Code).IsUnique(); Ref<Contract, Organization>(nameof(Contract.OrganizationId)); Ref<Contract, Account>(nameof(Contract.DefaultPhysicianAccountId)); Ref<Contract, PathwayVersion>(nameof(Contract.DefaultPathwayVersionId));
        var member = Table<ContractMember>(); member.HasIndex(x => new { x.ContractId, x.PersonId }).IsUnique(); Ref<ContractMember, Contract>(nameof(ContractMember.ContractId)); Ref<ContractMember, Person>(nameof(ContractMember.PersonId)); Ref<ContractMember, PathwayVersion>(nameof(ContractMember.PathwayVersionId));
        var episode = Table<CareEpisode>(); episode.HasIndex(x => x.PublicId).IsUnique(); episode.HasIndex(x => x.ContractMemberId).IsUnique().HasFilter("[ContractMemberId] IS NOT NULL"); episode.HasIndex(x => new { x.HealthRecordId, x.State }); episode.Property(x => x.Version).IsRowVersion(); Ref<CareEpisode, HealthRecord>(nameof(CareEpisode.HealthRecordId)); Ref<CareEpisode, ContractMember>(nameof(CareEpisode.ContractMemberId)); Ref<CareEpisode, PathwayVersion>(nameof(CareEpisode.PathwayVersionId)); Ref<CareEpisode, Account>(nameof(CareEpisode.ResponsibleAccountId));
        Table<HospitalProfile>(); Ref<HospitalProfile, Account>(nameof(HospitalProfile.FallbackPhysicianAccountId));
        Table<Location>().HasIndex(x => x.Code).IsUnique(); Ref<Location, Location>(nameof(Location.ParentId));
        Table<ServiceUnit>().HasIndex(x => x.Code).IsUnique(); Table<Service>().HasIndex(x => x.Code).IsUnique();
        Table<Station>().HasIndex(x => x.Code).IsUnique(); Ref<Station, ServiceUnit>(nameof(Station.UnitId)); Ref<Station, Location>(nameof(Station.LocationId));
        Table<StationService>().HasIndex(x => new { x.StationId, x.ServiceId }).IsUnique(); Ref<StationService, Station>(nameof(StationService.StationId)); Ref<StationService, Service>(nameof(StationService.ServiceId));
        Table<ContractServiceCoverage>().HasIndex(x => new { x.ContractId, x.ServiceId }).IsUnique(); Ref<ContractServiceCoverage, Contract>(nameof(ContractServiceCoverage.ContractId)); Ref<ContractServiceCoverage, Service>(nameof(ContractServiceCoverage.ServiceId));
        Table<PathwayDefinition>().HasIndex(x => x.Code).IsUnique(); Table<PathwayVersion>().HasIndex(x => new { x.DefinitionId, x.Revision }).IsUnique(); Ref<PathwayVersion, PathwayDefinition>(nameof(PathwayVersion.DefinitionId));

        var appointment = Table<Appointment>(); appointment.HasIndex(x => new { x.EpisodeId, x.ScheduledAt }); appointment.Property(x => x.Version).IsRowVersion(); Ref<Appointment, CareEpisode>(nameof(Appointment.EpisodeId)); Ref<Appointment, ServiceUnit>(nameof(Appointment.UnitId)); Ref<Appointment, Service>(nameof(Appointment.ServiceId)); Ref<Appointment, Account>(nameof(Appointment.PhysicianAccountId));
        Table<AttendanceEvent>().HasIndex(x => new { x.EpisodeId, x.OccurredAt }); Ref<AttendanceEvent, CareEpisode>(nameof(AttendanceEvent.EpisodeId)); Ref<AttendanceEvent, Appointment>(nameof(AttendanceEvent.AppointmentId)); Ref<AttendanceEvent, Account>(nameof(AttendanceEvent.ActorAccountId));
        Table<InternalAdmission>(); Ref<InternalAdmission, CareEpisode>(nameof(InternalAdmission.EpisodeId)); Ref<InternalAdmission, Account>(nameof(InternalAdmission.ActorAccountId));
        Table<ProcessDefinition>().HasIndex(x => x.Code).IsUnique(); Table<ProcessDefinitionVersion>().HasIndex(x => new { x.DefinitionId, x.Revision }).IsUnique(); Ref<ProcessDefinitionVersion, ProcessDefinition>(nameof(ProcessDefinitionVersion.DefinitionId));
        Table<PathwayProcess>().HasIndex(x => new { x.PathwayVersionId, x.ProcessDefinitionVersionId }).IsUnique(); Ref<PathwayProcess, PathwayVersion>(nameof(PathwayProcess.PathwayVersionId)); Ref<PathwayProcess, ProcessDefinitionVersion>(nameof(PathwayProcess.ProcessDefinitionVersionId));
        Table<PlannedStep>().HasIndex(x => new { x.ProcessDefinitionVersionId, x.SortOrder }).IsUnique(); Ref<PlannedStep, ProcessDefinitionVersion>(nameof(PlannedStep.ProcessDefinitionVersionId)); Ref<PlannedStep, Service>(nameof(PlannedStep.ServiceId)); Ref<PlannedStep, Station>(nameof(PlannedStep.StationId));
        Table<StepDependency>().HasIndex(x => new { x.StepId, x.DependsOnStepId }).IsUnique(); Ref<StepDependency, PlannedStep>(nameof(StepDependency.StepId)); Ref<StepDependency, PlannedStep>(nameof(StepDependency.DependsOnStepId));
        Table<EpisodeStep>().HasIndex(x => new { x.EpisodeId, x.PlannedStepId }).IsUnique().HasFilter("[PlannedStepId] IS NOT NULL"); Ref<EpisodeStep, CareEpisode>(nameof(EpisodeStep.EpisodeId)); Ref<EpisodeStep, PlannedStep>(nameof(EpisodeStep.PlannedStepId)); Ref<EpisodeStep, Service>(nameof(EpisodeStep.ServiceId));
        var process = Table<ProcessInstance>(); process.HasIndex(x => x.PublicId).IsUnique(); process.Property(x => x.Version).IsRowVersion();
        process.HasIndex(x => x.PersonId, "UX_Process_ActiveMain").IsUnique().HasFilter("[IsActive] = 1 AND [ParentId] IS NULL");
        process.HasIndex(x => x.PersonId, "UX_Process_ActiveChild").IsUnique().HasFilter("[IsActive] = 1 AND [ParentId] IS NOT NULL");
        process.ToTable(t => t.HasCheckConstraint("CK_Process_ActiveState", "([IsActive] = 1 AND [State] IN (0,1)) OR ([IsActive] = 0 AND [State] IN (2,3,4))"));
        process.HasAlternateKey(x => new { x.Id, x.PersonId, x.EpisodeId });
        process.HasOne<ProcessInstance>().WithMany().HasForeignKey(x => new { x.ParentId, x.PersonId, x.EpisodeId }).HasPrincipalKey(x => new { x.Id, x.PersonId, x.EpisodeId }).OnDelete(DeleteBehavior.Restrict);
        Ref<ProcessInstance, Person>(nameof(ProcessInstance.PersonId)); Ref<ProcessInstance, CareEpisode>(nameof(ProcessInstance.EpisodeId)); Ref<ProcessInstance, ProcessDefinitionVersion>(nameof(ProcessInstance.DefinitionVersionId));
        var attempt = Table<StepAttempt>(); attempt.Property(x => x.Version).IsRowVersion(); attempt.HasIndex(x => x.PersonId).IsUnique().HasFilter("[IsActive] = 1");
        attempt.ToTable(t => t.HasCheckConstraint("CK_Attempt_ActiveState", "([IsActive] = 1 AND [State] IN (0,1,2,3)) OR ([IsActive] = 0 AND [State] IN (4,5,6,7))"));
        Ref<StepAttempt, Person>(nameof(StepAttempt.PersonId)); Ref<StepAttempt, ProcessInstance>(nameof(StepAttempt.ProcessInstanceId)); Ref<StepAttempt, EpisodeStep>(nameof(StepAttempt.EpisodeStepId)); Ref<StepAttempt, Station>(nameof(StepAttempt.StationId));
        Table<WorkflowEvent>().HasIndex(x => new { x.ProcessInstanceId, x.OccurredAt }); Ref<WorkflowEvent, ProcessInstance>(nameof(WorkflowEvent.ProcessInstanceId)); Ref<WorkflowEvent, StepAttempt>(nameof(WorkflowEvent.StepAttemptId)); Ref<WorkflowEvent, Account>(nameof(WorkflowEvent.ActorAccountId));

        Table<Concept>().HasIndex(x => x.Key).IsUnique(); Table<ConceptCoding>().HasIndex(x => new { x.System, x.Code }).IsUnique(); Ref<ConceptCoding, Concept>(nameof(ConceptCoding.ConceptId));
        Table<FormDefinition>().HasIndex(x => x.Code).IsUnique(); Table<FormVersion>().HasIndex(x => new { x.DefinitionId, x.Revision }).IsUnique(); Ref<FormVersion, FormDefinition>(nameof(FormVersion.DefinitionId));
        Table<FormItem>().HasIndex(x => new { x.FormVersionId, x.Code }).IsUnique(); Ref<FormItem, FormVersion>(nameof(FormItem.FormVersionId)); Ref<FormItem, Concept>(nameof(FormItem.ConceptId));
        Table<StepForm>().HasIndex(x => new { x.PlannedStepId, x.FormVersionId }).IsUnique(); Ref<StepForm, PlannedStep>(nameof(StepForm.PlannedStepId)); Ref<StepForm, FormVersion>(nameof(StepForm.FormVersionId));
        Table<FormResponse>().Property(x => x.Version).IsRowVersion(); Ref<FormResponse, HealthRecord>(nameof(FormResponse.HealthRecordId)); Ref<FormResponse, CareEpisode>(nameof(FormResponse.EpisodeId)); Ref<FormResponse, FormVersion>(nameof(FormResponse.FormVersionId)); Ref<FormResponse, Account>(nameof(FormResponse.ActorAccountId));
        Table<FormResponseVersion>().HasIndex(x => new { x.ResponseId, x.Revision }).IsUnique(); Ref<FormResponseVersion, FormResponse>(nameof(FormResponseVersion.ResponseId)); Ref<FormResponseVersion, Account>(nameof(FormResponseVersion.ActorAccountId));
        Table<FormAnswer>().HasIndex(x => new { x.ResponseVersionId, x.FormItemId }).IsUnique(); Ref<FormAnswer, FormResponseVersion>(nameof(FormAnswer.ResponseVersionId)); Ref<FormAnswer, FormItem>(nameof(FormAnswer.FormItemId)); Ref<FormAnswer, EntryVersion>(nameof(FormAnswer.EntryVersionId));
        Table<RecordEntry>().Property(x => x.Version).IsRowVersion(); Ref<RecordEntry, HealthRecord>(nameof(RecordEntry.HealthRecordId)); Ref<RecordEntry, CareEpisode>(nameof(RecordEntry.EpisodeId));
        Table<Observation>().HasIndex(x => x.RecordEntryId).IsUnique(); Ref<Observation, RecordEntry>(nameof(Observation.RecordEntryId)); Ref<Observation, Concept>(nameof(Observation.ConceptId));
        var entry = Table<EntryVersion>(); entry.HasIndex(x => new { x.RecordEntryId, x.Revision }).IsUnique(); entry.Property(x => x.NumericValue).HasPrecision(28, 10); Ref<EntryVersion, RecordEntry>(nameof(EntryVersion.RecordEntryId)); Ref<EntryVersion, Account>(nameof(EntryVersion.ActorAccountId));
        Table<EntryDecision>(); Ref<EntryDecision, EntryVersion>(nameof(EntryDecision.EntryVersionId)); Ref<EntryDecision, Account>(nameof(EntryDecision.ActorAccountId));
        Table<PriorUse>(); Ref<PriorUse, EntryVersion>(nameof(PriorUse.EntryVersionId)); Ref<PriorUse, FormResponseVersion>(nameof(PriorUse.ResponseVersionId)); Ref<PriorUse, Account>(nameof(PriorUse.ActorAccountId));

        Table<ExternalSource>().HasIndex(x => x.StableKey).IsUnique(); Table<ExternalConnection>(); Ref<ExternalConnection, ExternalSource>(nameof(ExternalConnection.SourceId));
        Table<ExternalDataset>().HasIndex(x => new { x.ConnectionId, x.StableKey }).IsUnique(); Ref<ExternalDataset, ExternalConnection>(nameof(ExternalDataset.ConnectionId));
        var externalId = Table<ExternalIdentity>(); externalId.Property(x => x.EntityKind).HasMaxLength(40); externalId.Property(x => x.ExternalKey).HasMaxLength(180); externalId.HasIndex(x => new { x.SourceId, x.EntityKind, x.ExternalKey }).IsUnique(); Ref<ExternalIdentity, ExternalSource>(nameof(ExternalIdentity.SourceId)); Ref<ExternalIdentity, Person>(nameof(ExternalIdentity.MatchedPersonId));
        Table<ExternalAdmission>().HasIndex(x => x.ExternalIdentityId).IsUnique(); Ref<ExternalAdmission, ExternalIdentity>(nameof(ExternalAdmission.ExternalIdentityId)); Ref<ExternalAdmission, Person>(nameof(ExternalAdmission.PersonId));
        Table<ExternalAdmissionLink>().HasIndex(x => x.ExternalAdmissionId).IsUnique(); Ref<ExternalAdmissionLink, ExternalAdmission>(nameof(ExternalAdmissionLink.ExternalAdmissionId)); Ref<ExternalAdmissionLink, InternalAdmission>(nameof(ExternalAdmissionLink.InternalAdmissionId)); Ref<ExternalAdmissionLink, Account>(nameof(ExternalAdmissionLink.ActorAccountId));
        Table<MappingVersion>().HasIndex(x => new { x.DatasetId, x.Revision }).IsUnique(); Ref<MappingVersion, ExternalDataset>(nameof(MappingVersion.DatasetId));
        var raw = Table<RawImport>(); raw.Property(x => x.ContentHash).HasMaxLength(64); raw.HasIndex(x => new { x.DatasetId, x.ExternalIdentityId, x.ContentHash }).IsUnique(); Ref<RawImport, ExternalDataset>(nameof(RawImport.DatasetId)); Ref<RawImport, ExternalIdentity>(nameof(RawImport.ExternalIdentityId)); Ref<RawImport, MappingVersion>(nameof(RawImport.MappingVersionId));
        Table<ExpectedResult>().Property(x => x.Version).IsRowVersion(); Ref<ExpectedResult, CareEpisode>(nameof(ExpectedResult.EpisodeId)); Ref<ExpectedResult, Service>(nameof(ExpectedResult.ServiceId)); Ref<ExpectedResult, EntryVersion>(nameof(ExpectedResult.EntryVersionId));

        Table<ReportTemplateVersion>().HasIndex(x => new { x.Code, x.Revision }).IsUnique(); Table<ReportVersion>().HasIndex(x => x.PublicId).IsUnique(); Ref<ReportVersion, HealthRecord>(nameof(ReportVersion.HealthRecordId)); Ref<ReportVersion, CareEpisode>(nameof(ReportVersion.EpisodeId)); Ref<ReportVersion, ReportVersion>(nameof(ReportVersion.PreviousReportVersionId)); Ref<ReportVersion, ReportTemplateVersion>(nameof(ReportVersion.TemplateVersionId)); Ref<ReportVersion, Account>(nameof(ReportVersion.PhysicianAccountId));
        Table<ReportItem>().HasIndex(x => new { x.ReportVersionId, x.EntryVersionId }).IsUnique(); Ref<ReportItem, ReportVersion>(nameof(ReportItem.ReportVersionId)); Ref<ReportItem, EntryVersion>(nameof(ReportItem.EntryVersionId));
        Table<Publication>().ToTable(t => t.HasCheckConstraint("CK_Publication_OneSubject", "([ReportVersionId] IS NULL AND [EntryVersionId] IS NOT NULL) OR ([ReportVersionId] IS NOT NULL AND [EntryVersionId] IS NULL)")); Ref<Publication, ReportVersion>(nameof(Publication.ReportVersionId)); Ref<Publication, EntryVersion>(nameof(Publication.EntryVersionId)); Ref<Publication, Account>(nameof(Publication.ActorAccountId));
        Table<ReportDelivery>(); Ref<ReportDelivery, ReportVersion>(nameof(ReportDelivery.ReportVersionId));
        var follow = Table<FollowUp>(); follow.HasIndex(x => new { x.ResponsibleAccountId, x.State, x.DueAt }); follow.Property(x => x.Version).IsRowVersion(); Ref<FollowUp, HealthRecord>(nameof(FollowUp.HealthRecordId)); Ref<FollowUp, CareEpisode>(nameof(FollowUp.EpisodeId)); Ref<FollowUp, Account>(nameof(FollowUp.ResponsibleAccountId));
        Table<FollowUpEvent>(); Ref<FollowUpEvent, FollowUp>(nameof(FollowUpEvent.FollowUpId)); Ref<FollowUpEvent, Account>(nameof(FollowUpEvent.ActorAccountId));
        Table<ResponsibilityAssignment>(); Ref<ResponsibilityAssignment, Account>(nameof(ResponsibilityAssignment.AccountId)); Ref<ResponsibilityAssignment, CareEpisode>(nameof(ResponsibilityAssignment.EpisodeId)); Ref<ResponsibilityAssignment, FollowUp>(nameof(ResponsibilityAssignment.FollowUpId)); Ref<ResponsibilityAssignment, ReportVersion>(nameof(ResponsibilityAssignment.ReportVersionId));
        Table<CommandReceipt>().HasIndex(x => new { x.ActorAccountId, x.CommandId }).IsUnique(); Ref<CommandReceipt, Account>(nameof(CommandReceipt.ActorAccountId));
        Table<AuditEvent>().HasIndex(x => new { x.HealthRecordId, x.CreatedAt }); Ref<AuditEvent, Account>(nameof(AuditEvent.ActorAccountId)); Ref<AuditEvent, HealthRecord>(nameof(AuditEvent.HealthRecordId));
        var outbox = Table<OutboxMessage>(); outbox.HasIndex(x => x.EventId).IsUnique(); outbox.HasIndex(x => new { x.CompletedAt, x.DeadLetteredAt, x.Priority, x.AvailableAt });

        // ستون‌های قابل جست‌وجو در SQL محدود و رابطه‌ای هستند؛ JSON فقط در داده خام/تنظیم/snapshot و payload عملیاتی.
        foreach (var type in m.Model.GetEntityTypes())
            foreach (var property in type.GetProperties().Where(x => x.ClrType == typeof(string)))
                if (property.GetMaxLength() is null && !property.Name.EndsWith("Json", StringComparison.Ordinal) && property.Name is not ("RawValue" or "ValueRaw"))
                    property.SetMaxLength(property.Name is "Code" or "Key" or "StableKey" or "System" ? 100 : 400);
    }
}
