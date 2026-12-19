IF SCHEMA_ID(N'v2') IS NULL EXEC(N'CREATE SCHEMA [v2];');
GO


CREATE TABLE [v2].[Concept] (
    [Id] bigint NOT NULL IDENTITY,
    [Key] nvarchar(100) NOT NULL,
    [Title] nvarchar(400) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Concept] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [v2].[ExternalSource] (
    [Id] bigint NOT NULL IDENTITY,
    [StableKey] nvarchar(100) NOT NULL,
    [Title] nvarchar(400) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ExternalSource] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [v2].[FormDefinition] (
    [Id] bigint NOT NULL IDENTITY,
    [Code] nvarchar(100) NOT NULL,
    [Title] nvarchar(400) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FormDefinition] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [v2].[Location] (
    [Id] bigint NOT NULL IDENTITY,
    [ParentId] bigint NULL,
    [Kind] nvarchar(400) NOT NULL,
    [Code] nvarchar(100) NOT NULL,
    [Title] nvarchar(400) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Location] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Location_Location_ParentId] FOREIGN KEY ([ParentId]) REFERENCES [v2].[Location] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[Organization] (
    [Id] bigint NOT NULL IDENTITY,
    [Title] nvarchar(400) NOT NULL,
    [Code] nvarchar(100) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Organization] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [v2].[OutboxMessage] (
    [Id] bigint NOT NULL IDENTITY,
    [EventId] uniqueidentifier NOT NULL,
    [Kind] nvarchar(400) NOT NULL,
    [PayloadJson] nvarchar(max) NOT NULL,
    [Priority] int NOT NULL,
    [Attempts] int NOT NULL,
    [AvailableAt] datetimeoffset NOT NULL,
    [CompletedAt] datetimeoffset NULL,
    [DeadLetteredAt] datetimeoffset NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_OutboxMessage] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [v2].[PathwayDefinition] (
    [Id] bigint NOT NULL IDENTITY,
    [Code] nvarchar(100) NOT NULL,
    [Title] nvarchar(400) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_PathwayDefinition] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [v2].[Person] (
    [Id] bigint NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [NationalId] nvarchar(10) NOT NULL,
    [FirstName] nvarchar(400) NOT NULL,
    [LastName] nvarchar(400) NOT NULL,
    [Mobile] nvarchar(20) NOT NULL,
    [BirthDate] date NULL,
    [Gender] nvarchar(400) NULL,
    [MergedIntoPersonId] bigint NULL,
    [Version] rowversion NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Person] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Person_Person_MergedIntoPersonId] FOREIGN KEY ([MergedIntoPersonId]) REFERENCES [v2].[Person] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ProcessDefinition] (
    [Id] bigint NOT NULL IDENTITY,
    [Code] nvarchar(100) NOT NULL,
    [Kind] int NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ProcessDefinition] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [v2].[ReportTemplateVersion] (
    [Id] bigint NOT NULL IDENTITY,
    [Code] nvarchar(100) NOT NULL,
    [Revision] int NOT NULL,
    [DefinitionJson] nvarchar(max) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ReportTemplateVersion] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [v2].[Service] (
    [Id] bigint NOT NULL IDENTITY,
    [Code] nvarchar(100) NOT NULL,
    [Title] nvarchar(400) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Service] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [v2].[ServiceUnit] (
    [Id] bigint NOT NULL IDENTITY,
    [Code] nvarchar(100) NOT NULL,
    [Title] nvarchar(400) NOT NULL,
    [DefaultQueueMode] int NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ServiceUnit] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [v2].[ConceptCoding] (
    [Id] bigint NOT NULL IDENTITY,
    [ConceptId] bigint NOT NULL,
    [System] nvarchar(100) NOT NULL,
    [Code] nvarchar(100) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ConceptCoding] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ConceptCoding_Concept_ConceptId] FOREIGN KEY ([ConceptId]) REFERENCES [v2].[Concept] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ExternalConnection] (
    [Id] bigint NOT NULL IDENTITY,
    [SourceId] bigint NOT NULL,
    [SecretReference] nvarchar(400) NOT NULL,
    [Driver] nvarchar(400) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ExternalConnection] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ExternalConnection_ExternalSource_SourceId] FOREIGN KEY ([SourceId]) REFERENCES [v2].[ExternalSource] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[FormVersion] (
    [Id] bigint NOT NULL IDENTITY,
    [DefinitionId] bigint NOT NULL,
    [Revision] int NOT NULL,
    [PublishedAt] datetimeoffset NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FormVersion] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FormVersion_FormDefinition_DefinitionId] FOREIGN KEY ([DefinitionId]) REFERENCES [v2].[FormDefinition] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[PathwayVersion] (
    [Id] bigint NOT NULL IDENTITY,
    [DefinitionId] bigint NOT NULL,
    [Revision] int NOT NULL,
    [PublishedAt] datetimeoffset NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_PathwayVersion] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PathwayVersion_PathwayDefinition_DefinitionId] FOREIGN KEY ([DefinitionId]) REFERENCES [v2].[PathwayDefinition] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[Account] (
    [Id] bigint NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [PersonId] bigint NOT NULL,
    [IsActive] bit NOT NULL,
    [Version] rowversion NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Account] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Account_Person_PersonId] FOREIGN KEY ([PersonId]) REFERENCES [v2].[Person] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ExternalIdentity] (
    [Id] bigint NOT NULL IDENTITY,
    [SourceId] bigint NOT NULL,
    [EntityKind] nvarchar(40) NOT NULL,
    [ExternalKey] nvarchar(180) NOT NULL,
    [MatchedPersonId] bigint NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ExternalIdentity] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ExternalIdentity_ExternalSource_SourceId] FOREIGN KEY ([SourceId]) REFERENCES [v2].[ExternalSource] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ExternalIdentity_Person_MatchedPersonId] FOREIGN KEY ([MatchedPersonId]) REFERENCES [v2].[Person] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[HealthRecord] (
    [Id] bigint NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [PersonId] bigint NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_HealthRecord] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_HealthRecord_Person_PersonId] FOREIGN KEY ([PersonId]) REFERENCES [v2].[Person] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ProcessDefinitionVersion] (
    [Id] bigint NOT NULL IDENTITY,
    [DefinitionId] bigint NOT NULL,
    [Revision] int NOT NULL,
    [PublishedAt] datetimeoffset NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ProcessDefinitionVersion] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ProcessDefinitionVersion_ProcessDefinition_DefinitionId] FOREIGN KEY ([DefinitionId]) REFERENCES [v2].[ProcessDefinition] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[Station] (
    [Id] bigint NOT NULL IDENTITY,
    [UnitId] bigint NOT NULL,
    [LocationId] bigint NULL,
    [Code] nvarchar(100) NOT NULL,
    [Title] nvarchar(400) NOT NULL,
    [QueueModeOverride] int NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Station] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Station_Location_LocationId] FOREIGN KEY ([LocationId]) REFERENCES [v2].[Location] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Station_ServiceUnit_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [v2].[ServiceUnit] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ExternalDataset] (
    [Id] bigint NOT NULL IDENTITY,
    [ConnectionId] bigint NOT NULL,
    [StableKey] nvarchar(100) NOT NULL,
    [Identifier] nvarchar(400) NOT NULL,
    [Watermark] nvarchar(400) NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ExternalDataset] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ExternalDataset_ExternalConnection_ConnectionId] FOREIGN KEY ([ConnectionId]) REFERENCES [v2].[ExternalConnection] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[FormItem] (
    [Id] bigint NOT NULL IDENTITY,
    [FormVersionId] bigint NOT NULL,
    [Code] nvarchar(100) NOT NULL,
    [ConceptId] bigint NULL,
    [SectionCode] nvarchar(400) NOT NULL,
    [Required] bit NOT NULL,
    [VisibilityRuleJson] nvarchar(max) NULL,
    [ReusePolicy] int NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FormItem] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FormItem_Concept_ConceptId] FOREIGN KEY ([ConceptId]) REFERENCES [v2].[Concept] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FormItem_FormVersion_FormVersionId] FOREIGN KEY ([FormVersionId]) REFERENCES [v2].[FormVersion] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[AccountCredential] (
    [Id] bigint NOT NULL IDENTITY,
    [AccountId] bigint NOT NULL,
    [PasswordSalt] nvarchar(32) NULL,
    [PasswordHash] nvarchar(64) NULL,
    [ActivationHash] nvarchar(64) NULL,
    [ActivationExpiresAt] datetimeoffset NULL,
    [Generation] int NOT NULL,
    [FailedAttempts] int NOT NULL,
    [LockedUntil] datetimeoffset NULL,
    [Version] rowversion NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_AccountCredential] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AccountCredential_Account_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[CommandReceipt] (
    [Id] bigint NOT NULL IDENTITY,
    [CommandId] uniqueidentifier NOT NULL,
    [ActorAccountId] bigint NOT NULL,
    [Operation] nvarchar(400) NOT NULL,
    [RequestHash] nvarchar(400) NOT NULL,
    [ResultJson] nvarchar(max) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_CommandReceipt] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CommandReceipt_Account_ActorAccountId] FOREIGN KEY ([ActorAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[Contract] (
    [Id] bigint NOT NULL IDENTITY,
    [OrganizationId] bigint NULL,
    [Code] nvarchar(100) NOT NULL,
    [Title] nvarchar(400) NOT NULL,
    [IsActive] bit NOT NULL,
    [StartsOn] date NULL,
    [EndsOn] date NULL,
    [DefaultPhysicianAccountId] bigint NULL,
    [DefaultPathwayVersionId] bigint NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Contract] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Contract_Account_DefaultPhysicianAccountId] FOREIGN KEY ([DefaultPhysicianAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Contract_Organization_OrganizationId] FOREIGN KEY ([OrganizationId]) REFERENCES [v2].[Organization] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Contract_PathwayVersion_DefaultPathwayVersionId] FOREIGN KEY ([DefaultPathwayVersionId]) REFERENCES [v2].[PathwayVersion] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[DuplicateCase] (
    [Id] bigint NOT NULL IDENTITY,
    [ExistingPersonId] bigint NOT NULL,
    [CandidateFingerprint] nvarchar(400) NOT NULL,
    [Reason] nvarchar(400) NOT NULL,
    [ResolvedAt] datetimeoffset NULL,
    [ResolvedByAccountId] bigint NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_DuplicateCase] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_DuplicateCase_Account_ResolvedByAccountId] FOREIGN KEY ([ResolvedByAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DuplicateCase_Person_ExistingPersonId] FOREIGN KEY ([ExistingPersonId]) REFERENCES [v2].[Person] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[HospitalProfile] (
    [Id] bigint NOT NULL IDENTITY,
    [Name] nvarchar(400) NOT NULL,
    [TimeZoneId] nvarchar(400) NOT NULL,
    [FallbackPhysicianAccountId] bigint NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_HospitalProfile] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_HospitalProfile_Account_FallbackPhysicianAccountId] FOREIGN KEY ([FallbackPhysicianAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[LoginChallenge] (
    [Id] bigint NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [AccountId] bigint NOT NULL,
    [CredentialGeneration] int NOT NULL,
    [IsActivation] bit NOT NULL,
    [CodeHash] nvarchar(64) NOT NULL,
    [MobileHash] nvarchar(64) NOT NULL,
    [ExpiresAt] datetimeoffset NOT NULL,
    [DeliveredAt] datetimeoffset NULL,
    [ConsumedAt] datetimeoffset NULL,
    [FailedAttempts] int NOT NULL,
    [Version] rowversion NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_LoginChallenge] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_LoginChallenge_Account_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[Session] (
    [Id] bigint NOT NULL IDENTITY,
    [AccountId] bigint NOT NULL,
    [TokenHash] nvarchar(64) NOT NULL,
    [ExpiresAt] datetimeoffset NOT NULL,
    [RevokedAt] datetimeoffset NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Session] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Session_Account_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ExternalAdmission] (
    [Id] bigint NOT NULL IDENTITY,
    [ExternalIdentityId] bigint NOT NULL,
    [PersonId] bigint NULL,
    [OccurredAt] datetimeoffset NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ExternalAdmission] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ExternalAdmission_ExternalIdentity_ExternalIdentityId] FOREIGN KEY ([ExternalIdentityId]) REFERENCES [v2].[ExternalIdentity] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ExternalAdmission_Person_PersonId] FOREIGN KEY ([PersonId]) REFERENCES [v2].[Person] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[AuditEvent] (
    [Id] bigint NOT NULL IDENTITY,
    [ActorAccountId] bigint NOT NULL,
    [HealthRecordId] bigint NULL,
    [Action] nvarchar(400) NOT NULL,
    [Reason] nvarchar(400) NULL,
    [CorrelationId] uniqueidentifier NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_AuditEvent] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AuditEvent_Account_ActorAccountId] FOREIGN KEY ([ActorAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_AuditEvent_HealthRecord_HealthRecordId] FOREIGN KEY ([HealthRecordId]) REFERENCES [v2].[HealthRecord] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[RecordGrant] (
    [Id] bigint NOT NULL IDENTITY,
    [AccountId] bigint NOT NULL,
    [HealthRecordId] bigint NOT NULL,
    [Scopes] int NOT NULL,
    [State] int NOT NULL,
    [ApprovedByAccountId] bigint NULL,
    [ValidUntil] datetimeoffset NULL,
    [RevokedAt] datetimeoffset NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_RecordGrant] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_RecordGrant_Account_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_RecordGrant_Account_ApprovedByAccountId] FOREIGN KEY ([ApprovedByAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_RecordGrant_HealthRecord_HealthRecordId] FOREIGN KEY ([HealthRecordId]) REFERENCES [v2].[HealthRecord] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[PathwayProcess] (
    [Id] bigint NOT NULL IDENTITY,
    [PathwayVersionId] bigint NOT NULL,
    [ProcessDefinitionVersionId] bigint NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_PathwayProcess] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PathwayProcess_PathwayVersion_PathwayVersionId] FOREIGN KEY ([PathwayVersionId]) REFERENCES [v2].[PathwayVersion] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PathwayProcess_ProcessDefinitionVersion_ProcessDefinitionVersionId] FOREIGN KEY ([ProcessDefinitionVersionId]) REFERENCES [v2].[ProcessDefinitionVersion] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[PlannedStep] (
    [Id] bigint NOT NULL IDENTITY,
    [ProcessDefinitionVersionId] bigint NOT NULL,
    [ServiceId] bigint NOT NULL,
    [StationId] bigint NULL,
    [SortOrder] int NOT NULL,
    [Required] bit NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_PlannedStep] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PlannedStep_ProcessDefinitionVersion_ProcessDefinitionVersionId] FOREIGN KEY ([ProcessDefinitionVersionId]) REFERENCES [v2].[ProcessDefinitionVersion] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PlannedStep_Service_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [v2].[Service] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PlannedStep_Station_StationId] FOREIGN KEY ([StationId]) REFERENCES [v2].[Station] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[StationService] (
    [Id] bigint NOT NULL IDENTITY,
    [StationId] bigint NOT NULL,
    [ServiceId] bigint NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_StationService] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_StationService_Service_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [v2].[Service] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_StationService_Station_StationId] FOREIGN KEY ([StationId]) REFERENCES [v2].[Station] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[MappingVersion] (
    [Id] bigint NOT NULL IDENTITY,
    [DatasetId] bigint NOT NULL,
    [Revision] int NOT NULL,
    [DefinitionJson] nvarchar(max) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_MappingVersion] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_MappingVersion_ExternalDataset_DatasetId] FOREIGN KEY ([DatasetId]) REFERENCES [v2].[ExternalDataset] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ContractMember] (
    [Id] bigint NOT NULL IDENTITY,
    [ContractId] bigint NOT NULL,
    [PersonId] bigint NOT NULL,
    [PersonnelCode] nvarchar(400) NULL,
    [PathwayVersionId] bigint NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ContractMember] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ContractMember_Contract_ContractId] FOREIGN KEY ([ContractId]) REFERENCES [v2].[Contract] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ContractMember_PathwayVersion_PathwayVersionId] FOREIGN KEY ([PathwayVersionId]) REFERENCES [v2].[PathwayVersion] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ContractMember_Person_PersonId] FOREIGN KEY ([PersonId]) REFERENCES [v2].[Person] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ContractServiceCoverage] (
    [Id] bigint NOT NULL IDENTITY,
    [ContractId] bigint NOT NULL,
    [ServiceId] bigint NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ContractServiceCoverage] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ContractServiceCoverage_Contract_ContractId] FOREIGN KEY ([ContractId]) REFERENCES [v2].[Contract] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ContractServiceCoverage_Service_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [v2].[Service] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[RoleAssignment] (
    [Id] bigint NOT NULL IDENTITY,
    [AccountId] bigint NOT NULL,
    [Role] int NOT NULL,
    [ContractId] bigint NULL,
    [ValidUntil] datetimeoffset NULL,
    [RevokedAt] datetimeoffset NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_RoleAssignment] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_RoleAssignment_Account_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_RoleAssignment_Contract_ContractId] FOREIGN KEY ([ContractId]) REFERENCES [v2].[Contract] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[StepDependency] (
    [Id] bigint NOT NULL IDENTITY,
    [StepId] bigint NOT NULL,
    [DependsOnStepId] bigint NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_StepDependency] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_StepDependency_PlannedStep_DependsOnStepId] FOREIGN KEY ([DependsOnStepId]) REFERENCES [v2].[PlannedStep] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_StepDependency_PlannedStep_StepId] FOREIGN KEY ([StepId]) REFERENCES [v2].[PlannedStep] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[StepForm] (
    [Id] bigint NOT NULL IDENTITY,
    [PlannedStepId] bigint NOT NULL,
    [FormVersionId] bigint NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_StepForm] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_StepForm_FormVersion_FormVersionId] FOREIGN KEY ([FormVersionId]) REFERENCES [v2].[FormVersion] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_StepForm_PlannedStep_PlannedStepId] FOREIGN KEY ([PlannedStepId]) REFERENCES [v2].[PlannedStep] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[RawImport] (
    [Id] bigint NOT NULL IDENTITY,
    [DatasetId] bigint NOT NULL,
    [ExternalIdentityId] bigint NOT NULL,
    [MappingVersionId] bigint NULL,
    [ContentHash] nvarchar(64) NOT NULL,
    [RawJson] nvarchar(max) NOT NULL,
    [ReceivedAt] datetimeoffset NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_RawImport] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_RawImport_ExternalDataset_DatasetId] FOREIGN KEY ([DatasetId]) REFERENCES [v2].[ExternalDataset] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_RawImport_ExternalIdentity_ExternalIdentityId] FOREIGN KEY ([ExternalIdentityId]) REFERENCES [v2].[ExternalIdentity] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_RawImport_MappingVersion_MappingVersionId] FOREIGN KEY ([MappingVersionId]) REFERENCES [v2].[MappingVersion] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[CareEpisode] (
    [Id] bigint NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [HealthRecordId] bigint NOT NULL,
    [ContractMemberId] bigint NULL,
    [PathwayVersionId] bigint NOT NULL,
    [State] int NOT NULL,
    [StartedAt] datetimeoffset NULL,
    [DispositionedAt] datetimeoffset NULL,
    [ResponsibleAccountId] bigint NOT NULL,
    [Version] rowversion NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_CareEpisode] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CareEpisode_Account_ResponsibleAccountId] FOREIGN KEY ([ResponsibleAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_CareEpisode_ContractMember_ContractMemberId] FOREIGN KEY ([ContractMemberId]) REFERENCES [v2].[ContractMember] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_CareEpisode_HealthRecord_HealthRecordId] FOREIGN KEY ([HealthRecordId]) REFERENCES [v2].[HealthRecord] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_CareEpisode_PathwayVersion_PathwayVersionId] FOREIGN KEY ([PathwayVersionId]) REFERENCES [v2].[PathwayVersion] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[Appointment] (
    [Id] bigint NOT NULL IDENTITY,
    [EpisodeId] bigint NOT NULL,
    [UnitId] bigint NULL,
    [ServiceId] bigint NULL,
    [PhysicianAccountId] bigint NULL,
    [ScheduledAt] datetimeoffset NOT NULL,
    [State] int NOT NULL,
    [DispositionReason] nvarchar(400) NULL,
    [Version] rowversion NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Appointment] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Appointment_Account_PhysicianAccountId] FOREIGN KEY ([PhysicianAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Appointment_CareEpisode_EpisodeId] FOREIGN KEY ([EpisodeId]) REFERENCES [v2].[CareEpisode] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Appointment_ServiceUnit_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [v2].[ServiceUnit] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Appointment_Service_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [v2].[Service] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[EpisodeStep] (
    [Id] bigint NOT NULL IDENTITY,
    [EpisodeId] bigint NOT NULL,
    [PlannedStepId] bigint NULL,
    [ServiceId] bigint NOT NULL,
    [Disposition] int NOT NULL,
    [Reason] nvarchar(400) NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_EpisodeStep] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_EpisodeStep_CareEpisode_EpisodeId] FOREIGN KEY ([EpisodeId]) REFERENCES [v2].[CareEpisode] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_EpisodeStep_PlannedStep_PlannedStepId] FOREIGN KEY ([PlannedStepId]) REFERENCES [v2].[PlannedStep] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_EpisodeStep_Service_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [v2].[Service] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[FollowUp] (
    [Id] bigint NOT NULL IDENTITY,
    [HealthRecordId] bigint NOT NULL,
    [EpisodeId] bigint NULL,
    [ResponsibleAccountId] bigint NOT NULL,
    [DueAt] datetimeoffset NOT NULL,
    [State] int NOT NULL,
    [Version] rowversion NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FollowUp] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FollowUp_Account_ResponsibleAccountId] FOREIGN KEY ([ResponsibleAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FollowUp_CareEpisode_EpisodeId] FOREIGN KEY ([EpisodeId]) REFERENCES [v2].[CareEpisode] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FollowUp_HealthRecord_HealthRecordId] FOREIGN KEY ([HealthRecordId]) REFERENCES [v2].[HealthRecord] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[FormResponse] (
    [Id] bigint NOT NULL IDENTITY,
    [HealthRecordId] bigint NOT NULL,
    [EpisodeId] bigint NULL,
    [FormVersionId] bigint NOT NULL,
    [ActorAccountId] bigint NOT NULL,
    [Version] rowversion NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FormResponse] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FormResponse_Account_ActorAccountId] FOREIGN KEY ([ActorAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FormResponse_CareEpisode_EpisodeId] FOREIGN KEY ([EpisodeId]) REFERENCES [v2].[CareEpisode] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FormResponse_FormVersion_FormVersionId] FOREIGN KEY ([FormVersionId]) REFERENCES [v2].[FormVersion] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FormResponse_HealthRecord_HealthRecordId] FOREIGN KEY ([HealthRecordId]) REFERENCES [v2].[HealthRecord] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[InternalAdmission] (
    [Id] bigint NOT NULL IDENTITY,
    [EpisodeId] bigint NOT NULL,
    [AdmittedAt] datetimeoffset NOT NULL,
    [ActorAccountId] bigint NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_InternalAdmission] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_InternalAdmission_Account_ActorAccountId] FOREIGN KEY ([ActorAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_InternalAdmission_CareEpisode_EpisodeId] FOREIGN KEY ([EpisodeId]) REFERENCES [v2].[CareEpisode] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ProcessInstance] (
    [Id] bigint NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [PersonId] bigint NOT NULL,
    [EpisodeId] bigint NOT NULL,
    [DefinitionVersionId] bigint NOT NULL,
    [ParentId] bigint NULL,
    [Kind] int NOT NULL,
    [State] int NOT NULL,
    [IsActive] bit NOT NULL,
    [EndedAt] datetimeoffset NULL,
    [Version] rowversion NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ProcessInstance] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_ProcessInstance_Id_PersonId_EpisodeId] UNIQUE ([Id], [PersonId], [EpisodeId]),
    CONSTRAINT [CK_Process_ActiveState] CHECK (([IsActive] = 1 AND [State] IN (0,1)) OR ([IsActive] = 0 AND [State] IN (2,3,4))),
    CONSTRAINT [FK_ProcessInstance_CareEpisode_EpisodeId] FOREIGN KEY ([EpisodeId]) REFERENCES [v2].[CareEpisode] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProcessInstance_Person_PersonId] FOREIGN KEY ([PersonId]) REFERENCES [v2].[Person] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProcessInstance_ProcessDefinitionVersion_DefinitionVersionId] FOREIGN KEY ([DefinitionVersionId]) REFERENCES [v2].[ProcessDefinitionVersion] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProcessInstance_ProcessInstance_ParentId_PersonId_EpisodeId] FOREIGN KEY ([ParentId], [PersonId], [EpisodeId]) REFERENCES [v2].[ProcessInstance] ([Id], [PersonId], [EpisodeId]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[RecordEntry] (
    [Id] bigint NOT NULL IDENTITY,
    [HealthRecordId] bigint NOT NULL,
    [EpisodeId] bigint NULL,
    [Version] rowversion NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_RecordEntry] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_RecordEntry_CareEpisode_EpisodeId] FOREIGN KEY ([EpisodeId]) REFERENCES [v2].[CareEpisode] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_RecordEntry_HealthRecord_HealthRecordId] FOREIGN KEY ([HealthRecordId]) REFERENCES [v2].[HealthRecord] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ReportVersion] (
    [Id] bigint NOT NULL IDENTITY,
    [PublicId] uniqueidentifier NOT NULL,
    [HealthRecordId] bigint NOT NULL,
    [EpisodeId] bigint NULL,
    [PreviousReportVersionId] bigint NULL,
    [TemplateVersionId] bigint NOT NULL,
    [PhysicianAccountId] bigint NOT NULL,
    [State] int NOT NULL,
    [SnapshotJson] nvarchar(max) NOT NULL,
    [IssuedAt] datetimeoffset NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ReportVersion] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ReportVersion_Account_PhysicianAccountId] FOREIGN KEY ([PhysicianAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ReportVersion_CareEpisode_EpisodeId] FOREIGN KEY ([EpisodeId]) REFERENCES [v2].[CareEpisode] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ReportVersion_HealthRecord_HealthRecordId] FOREIGN KEY ([HealthRecordId]) REFERENCES [v2].[HealthRecord] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ReportVersion_ReportTemplateVersion_TemplateVersionId] FOREIGN KEY ([TemplateVersionId]) REFERENCES [v2].[ReportTemplateVersion] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ReportVersion_ReportVersion_PreviousReportVersionId] FOREIGN KEY ([PreviousReportVersionId]) REFERENCES [v2].[ReportVersion] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[AttendanceEvent] (
    [Id] bigint NOT NULL IDENTITY,
    [EpisodeId] bigint NOT NULL,
    [AppointmentId] bigint NULL,
    [ActorAccountId] bigint NOT NULL,
    [OccurredAt] datetimeoffset NOT NULL,
    [IsExit] bit NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_AttendanceEvent] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AttendanceEvent_Account_ActorAccountId] FOREIGN KEY ([ActorAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_AttendanceEvent_Appointment_AppointmentId] FOREIGN KEY ([AppointmentId]) REFERENCES [v2].[Appointment] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_AttendanceEvent_CareEpisode_EpisodeId] FOREIGN KEY ([EpisodeId]) REFERENCES [v2].[CareEpisode] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[FollowUpEvent] (
    [Id] bigint NOT NULL IDENTITY,
    [FollowUpId] bigint NOT NULL,
    [ActorAccountId] bigint NOT NULL,
    [Kind] nvarchar(400) NOT NULL,
    [EvidenceReference] nvarchar(400) NULL,
    [Reason] nvarchar(400) NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FollowUpEvent] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FollowUpEvent_Account_ActorAccountId] FOREIGN KEY ([ActorAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FollowUpEvent_FollowUp_FollowUpId] FOREIGN KEY ([FollowUpId]) REFERENCES [v2].[FollowUp] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[FormResponseVersion] (
    [Id] bigint NOT NULL IDENTITY,
    [ResponseId] bigint NOT NULL,
    [Revision] int NOT NULL,
    [State] int NOT NULL,
    [ActorAccountId] bigint NOT NULL,
    [RecordedAt] datetimeoffset NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FormResponseVersion] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FormResponseVersion_Account_ActorAccountId] FOREIGN KEY ([ActorAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FormResponseVersion_FormResponse_ResponseId] FOREIGN KEY ([ResponseId]) REFERENCES [v2].[FormResponse] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ExternalAdmissionLink] (
    [Id] bigint NOT NULL IDENTITY,
    [ExternalAdmissionId] bigint NOT NULL,
    [InternalAdmissionId] bigint NOT NULL,
    [ActorAccountId] bigint NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ExternalAdmissionLink] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ExternalAdmissionLink_Account_ActorAccountId] FOREIGN KEY ([ActorAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ExternalAdmissionLink_ExternalAdmission_ExternalAdmissionId] FOREIGN KEY ([ExternalAdmissionId]) REFERENCES [v2].[ExternalAdmission] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ExternalAdmissionLink_InternalAdmission_InternalAdmissionId] FOREIGN KEY ([InternalAdmissionId]) REFERENCES [v2].[InternalAdmission] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[StepAttempt] (
    [Id] bigint NOT NULL IDENTITY,
    [PersonId] bigint NOT NULL,
    [ProcessInstanceId] bigint NOT NULL,
    [EpisodeStepId] bigint NOT NULL,
    [StationId] bigint NULL,
    [State] int NOT NULL,
    [IsActive] bit NOT NULL,
    [EndedAt] datetimeoffset NULL,
    [Version] rowversion NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_StepAttempt] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Attempt_ActiveState] CHECK (([IsActive] = 1 AND [State] IN (0,1,2,3)) OR ([IsActive] = 0 AND [State] IN (4,5,6,7))),
    CONSTRAINT [FK_StepAttempt_EpisodeStep_EpisodeStepId] FOREIGN KEY ([EpisodeStepId]) REFERENCES [v2].[EpisodeStep] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_StepAttempt_Person_PersonId] FOREIGN KEY ([PersonId]) REFERENCES [v2].[Person] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_StepAttempt_ProcessInstance_ProcessInstanceId] FOREIGN KEY ([ProcessInstanceId]) REFERENCES [v2].[ProcessInstance] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_StepAttempt_Station_StationId] FOREIGN KEY ([StationId]) REFERENCES [v2].[Station] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[EntryVersion] (
    [Id] bigint NOT NULL IDENTITY,
    [RecordEntryId] bigint NOT NULL,
    [Revision] int NOT NULL,
    [State] int NOT NULL,
    [RawValue] nvarchar(max) NULL,
    [NumericValue] decimal(28,10) NULL,
    [ValueCode] nvarchar(400) NULL,
    [Unit] nvarchar(400) NULL,
    [Method] nvarchar(400) NULL,
    [Specimen] nvarchar(400) NULL,
    [Source] nvarchar(400) NOT NULL,
    [ActorAccountId] bigint NOT NULL,
    [OccurredAt] datetimeoffset NULL,
    [RecordedAt] datetimeoffset NOT NULL,
    [ReceivedAt] datetimeoffset NULL,
    [VerifiedAt] datetimeoffset NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_EntryVersion] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_EntryVersion_Account_ActorAccountId] FOREIGN KEY ([ActorAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_EntryVersion_RecordEntry_RecordEntryId] FOREIGN KEY ([RecordEntryId]) REFERENCES [v2].[RecordEntry] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[Observation] (
    [Id] bigint NOT NULL IDENTITY,
    [RecordEntryId] bigint NOT NULL,
    [ConceptId] bigint NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Observation] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Observation_Concept_ConceptId] FOREIGN KEY ([ConceptId]) REFERENCES [v2].[Concept] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Observation_RecordEntry_RecordEntryId] FOREIGN KEY ([RecordEntryId]) REFERENCES [v2].[RecordEntry] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ReportDelivery] (
    [Id] bigint NOT NULL IDENTITY,
    [ReportVersionId] bigint NOT NULL,
    [Channel] nvarchar(400) NOT NULL,
    [State] nvarchar(400) NOT NULL,
    [DeliveredAt] datetimeoffset NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ReportDelivery] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ReportDelivery_ReportVersion_ReportVersionId] FOREIGN KEY ([ReportVersionId]) REFERENCES [v2].[ReportVersion] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ResponsibilityAssignment] (
    [Id] bigint NOT NULL IDENTITY,
    [AccountId] bigint NOT NULL,
    [EpisodeId] bigint NULL,
    [FollowUpId] bigint NULL,
    [ReportVersionId] bigint NULL,
    [ReleasedAt] datetimeoffset NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ResponsibilityAssignment] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ResponsibilityAssignment_Account_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ResponsibilityAssignment_CareEpisode_EpisodeId] FOREIGN KEY ([EpisodeId]) REFERENCES [v2].[CareEpisode] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ResponsibilityAssignment_FollowUp_FollowUpId] FOREIGN KEY ([FollowUpId]) REFERENCES [v2].[FollowUp] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ResponsibilityAssignment_ReportVersion_ReportVersionId] FOREIGN KEY ([ReportVersionId]) REFERENCES [v2].[ReportVersion] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[WorkflowEvent] (
    [Id] bigint NOT NULL IDENTITY,
    [ProcessInstanceId] bigint NOT NULL,
    [StepAttemptId] bigint NULL,
    [ActorAccountId] bigint NOT NULL,
    [EventType] nvarchar(400) NOT NULL,
    [Reason] nvarchar(400) NULL,
    [OccurredAt] datetimeoffset NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_WorkflowEvent] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_WorkflowEvent_Account_ActorAccountId] FOREIGN KEY ([ActorAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_WorkflowEvent_ProcessInstance_ProcessInstanceId] FOREIGN KEY ([ProcessInstanceId]) REFERENCES [v2].[ProcessInstance] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_WorkflowEvent_StepAttempt_StepAttemptId] FOREIGN KEY ([StepAttemptId]) REFERENCES [v2].[StepAttempt] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[EntryDecision] (
    [Id] bigint NOT NULL IDENTITY,
    [EntryVersionId] bigint NOT NULL,
    [ActorAccountId] bigint NOT NULL,
    [Decision] nvarchar(400) NOT NULL,
    [Reason] nvarchar(400) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_EntryDecision] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_EntryDecision_Account_ActorAccountId] FOREIGN KEY ([ActorAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_EntryDecision_EntryVersion_EntryVersionId] FOREIGN KEY ([EntryVersionId]) REFERENCES [v2].[EntryVersion] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ExpectedResult] (
    [Id] bigint NOT NULL IDENTITY,
    [EpisodeId] bigint NOT NULL,
    [ServiceId] bigint NULL,
    [State] int NOT NULL,
    [EntryVersionId] bigint NULL,
    [WaiverReason] nvarchar(400) NULL,
    [Version] rowversion NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ExpectedResult] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ExpectedResult_CareEpisode_EpisodeId] FOREIGN KEY ([EpisodeId]) REFERENCES [v2].[CareEpisode] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ExpectedResult_EntryVersion_EntryVersionId] FOREIGN KEY ([EntryVersionId]) REFERENCES [v2].[EntryVersion] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ExpectedResult_Service_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [v2].[Service] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[FormAnswer] (
    [Id] bigint NOT NULL IDENTITY,
    [ResponseVersionId] bigint NOT NULL,
    [FormItemId] bigint NOT NULL,
    [ValueCode] nvarchar(400) NULL,
    [ValueRaw] nvarchar(max) NULL,
    [EntryVersionId] bigint NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FormAnswer] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FormAnswer_EntryVersion_EntryVersionId] FOREIGN KEY ([EntryVersionId]) REFERENCES [v2].[EntryVersion] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FormAnswer_FormItem_FormItemId] FOREIGN KEY ([FormItemId]) REFERENCES [v2].[FormItem] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FormAnswer_FormResponseVersion_ResponseVersionId] FOREIGN KEY ([ResponseVersionId]) REFERENCES [v2].[FormResponseVersion] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[PriorUse] (
    [Id] bigint NOT NULL IDENTITY,
    [EntryVersionId] bigint NOT NULL,
    [ResponseVersionId] bigint NOT NULL,
    [ActorAccountId] bigint NOT NULL,
    [ConfirmedAt] datetimeoffset NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_PriorUse] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PriorUse_Account_ActorAccountId] FOREIGN KEY ([ActorAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PriorUse_EntryVersion_EntryVersionId] FOREIGN KEY ([EntryVersionId]) REFERENCES [v2].[EntryVersion] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PriorUse_FormResponseVersion_ResponseVersionId] FOREIGN KEY ([ResponseVersionId]) REFERENCES [v2].[FormResponseVersion] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[Publication] (
    [Id] bigint NOT NULL IDENTITY,
    [ReportVersionId] bigint NULL,
    [EntryVersionId] bigint NULL,
    [ActorAccountId] bigint NOT NULL,
    [PublishedAt] datetimeoffset NOT NULL,
    [RevokedAt] datetimeoffset NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Publication] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Publication_OneSubject] CHECK (([ReportVersionId] IS NULL AND [EntryVersionId] IS NOT NULL) OR ([ReportVersionId] IS NOT NULL AND [EntryVersionId] IS NULL)),
    CONSTRAINT [FK_Publication_Account_ActorAccountId] FOREIGN KEY ([ActorAccountId]) REFERENCES [v2].[Account] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Publication_EntryVersion_EntryVersionId] FOREIGN KEY ([EntryVersionId]) REFERENCES [v2].[EntryVersion] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Publication_ReportVersion_ReportVersionId] FOREIGN KEY ([ReportVersionId]) REFERENCES [v2].[ReportVersion] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [v2].[ReportItem] (
    [Id] bigint NOT NULL IDENTITY,
    [ReportVersionId] bigint NOT NULL,
    [EntryVersionId] bigint NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ReportItem] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ReportItem_EntryVersion_EntryVersionId] FOREIGN KEY ([EntryVersionId]) REFERENCES [v2].[EntryVersion] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ReportItem_ReportVersion_ReportVersionId] FOREIGN KEY ([ReportVersionId]) REFERENCES [v2].[ReportVersion] ([Id]) ON DELETE NO ACTION
);
GO


CREATE UNIQUE INDEX [IX_Account_PersonId] ON [v2].[Account] ([PersonId]) WHERE [IsActive] = 1;
GO


CREATE UNIQUE INDEX [IX_Account_PublicId] ON [v2].[Account] ([PublicId]);
GO


CREATE UNIQUE INDEX [IX_AccountCredential_AccountId] ON [v2].[AccountCredential] ([AccountId]);
GO


CREATE INDEX [IX_Appointment_EpisodeId_ScheduledAt] ON [v2].[Appointment] ([EpisodeId], [ScheduledAt]);
GO


CREATE INDEX [IX_Appointment_PhysicianAccountId] ON [v2].[Appointment] ([PhysicianAccountId]);
GO


CREATE INDEX [IX_Appointment_ServiceId] ON [v2].[Appointment] ([ServiceId]);
GO


CREATE INDEX [IX_Appointment_UnitId] ON [v2].[Appointment] ([UnitId]);
GO


CREATE INDEX [IX_AttendanceEvent_ActorAccountId] ON [v2].[AttendanceEvent] ([ActorAccountId]);
GO


CREATE INDEX [IX_AttendanceEvent_AppointmentId] ON [v2].[AttendanceEvent] ([AppointmentId]);
GO


CREATE INDEX [IX_AttendanceEvent_EpisodeId_OccurredAt] ON [v2].[AttendanceEvent] ([EpisodeId], [OccurredAt]);
GO


CREATE INDEX [IX_AuditEvent_ActorAccountId] ON [v2].[AuditEvent] ([ActorAccountId]);
GO


CREATE INDEX [IX_AuditEvent_HealthRecordId_CreatedAt] ON [v2].[AuditEvent] ([HealthRecordId], [CreatedAt]);
GO


CREATE UNIQUE INDEX [IX_CareEpisode_ContractMemberId] ON [v2].[CareEpisode] ([ContractMemberId]) WHERE [ContractMemberId] IS NOT NULL;
GO


CREATE INDEX [IX_CareEpisode_HealthRecordId_State] ON [v2].[CareEpisode] ([HealthRecordId], [State]);
GO


CREATE INDEX [IX_CareEpisode_PathwayVersionId] ON [v2].[CareEpisode] ([PathwayVersionId]);
GO


CREATE UNIQUE INDEX [IX_CareEpisode_PublicId] ON [v2].[CareEpisode] ([PublicId]);
GO


CREATE INDEX [IX_CareEpisode_ResponsibleAccountId] ON [v2].[CareEpisode] ([ResponsibleAccountId]);
GO


CREATE UNIQUE INDEX [IX_CommandReceipt_ActorAccountId_CommandId] ON [v2].[CommandReceipt] ([ActorAccountId], [CommandId]);
GO


CREATE UNIQUE INDEX [IX_Concept_Key] ON [v2].[Concept] ([Key]);
GO


CREATE INDEX [IX_ConceptCoding_ConceptId] ON [v2].[ConceptCoding] ([ConceptId]);
GO


CREATE UNIQUE INDEX [IX_ConceptCoding_System_Code] ON [v2].[ConceptCoding] ([System], [Code]);
GO


CREATE UNIQUE INDEX [IX_Contract_Code] ON [v2].[Contract] ([Code]);
GO


CREATE INDEX [IX_Contract_DefaultPathwayVersionId] ON [v2].[Contract] ([DefaultPathwayVersionId]);
GO


CREATE INDEX [IX_Contract_DefaultPhysicianAccountId] ON [v2].[Contract] ([DefaultPhysicianAccountId]);
GO


CREATE INDEX [IX_Contract_OrganizationId] ON [v2].[Contract] ([OrganizationId]);
GO


CREATE UNIQUE INDEX [IX_ContractMember_ContractId_PersonId] ON [v2].[ContractMember] ([ContractId], [PersonId]);
GO


CREATE INDEX [IX_ContractMember_PathwayVersionId] ON [v2].[ContractMember] ([PathwayVersionId]);
GO


CREATE INDEX [IX_ContractMember_PersonId] ON [v2].[ContractMember] ([PersonId]);
GO


CREATE UNIQUE INDEX [IX_ContractServiceCoverage_ContractId_ServiceId] ON [v2].[ContractServiceCoverage] ([ContractId], [ServiceId]);
GO


CREATE INDEX [IX_ContractServiceCoverage_ServiceId] ON [v2].[ContractServiceCoverage] ([ServiceId]);
GO


CREATE INDEX [IX_DuplicateCase_ExistingPersonId] ON [v2].[DuplicateCase] ([ExistingPersonId]);
GO


CREATE INDEX [IX_DuplicateCase_ResolvedByAccountId] ON [v2].[DuplicateCase] ([ResolvedByAccountId]);
GO


CREATE INDEX [IX_EntryDecision_ActorAccountId] ON [v2].[EntryDecision] ([ActorAccountId]);
GO


CREATE INDEX [IX_EntryDecision_EntryVersionId] ON [v2].[EntryDecision] ([EntryVersionId]);
GO


CREATE INDEX [IX_EntryVersion_ActorAccountId] ON [v2].[EntryVersion] ([ActorAccountId]);
GO


CREATE UNIQUE INDEX [IX_EntryVersion_RecordEntryId_Revision] ON [v2].[EntryVersion] ([RecordEntryId], [Revision]);
GO


CREATE UNIQUE INDEX [IX_EpisodeStep_EpisodeId_PlannedStepId] ON [v2].[EpisodeStep] ([EpisodeId], [PlannedStepId]) WHERE [PlannedStepId] IS NOT NULL;
GO


CREATE INDEX [IX_EpisodeStep_PlannedStepId] ON [v2].[EpisodeStep] ([PlannedStepId]);
GO


CREATE INDEX [IX_EpisodeStep_ServiceId] ON [v2].[EpisodeStep] ([ServiceId]);
GO


CREATE INDEX [IX_ExpectedResult_EntryVersionId] ON [v2].[ExpectedResult] ([EntryVersionId]);
GO


CREATE INDEX [IX_ExpectedResult_EpisodeId] ON [v2].[ExpectedResult] ([EpisodeId]);
GO


CREATE INDEX [IX_ExpectedResult_ServiceId] ON [v2].[ExpectedResult] ([ServiceId]);
GO


CREATE UNIQUE INDEX [IX_ExternalAdmission_ExternalIdentityId] ON [v2].[ExternalAdmission] ([ExternalIdentityId]);
GO


CREATE INDEX [IX_ExternalAdmission_PersonId] ON [v2].[ExternalAdmission] ([PersonId]);
GO


CREATE INDEX [IX_ExternalAdmissionLink_ActorAccountId] ON [v2].[ExternalAdmissionLink] ([ActorAccountId]);
GO


CREATE UNIQUE INDEX [IX_ExternalAdmissionLink_ExternalAdmissionId] ON [v2].[ExternalAdmissionLink] ([ExternalAdmissionId]);
GO


CREATE INDEX [IX_ExternalAdmissionLink_InternalAdmissionId] ON [v2].[ExternalAdmissionLink] ([InternalAdmissionId]);
GO


CREATE INDEX [IX_ExternalConnection_SourceId] ON [v2].[ExternalConnection] ([SourceId]);
GO


CREATE UNIQUE INDEX [IX_ExternalDataset_ConnectionId_StableKey] ON [v2].[ExternalDataset] ([ConnectionId], [StableKey]);
GO


CREATE INDEX [IX_ExternalIdentity_MatchedPersonId] ON [v2].[ExternalIdentity] ([MatchedPersonId]);
GO


CREATE UNIQUE INDEX [IX_ExternalIdentity_SourceId_EntityKind_ExternalKey] ON [v2].[ExternalIdentity] ([SourceId], [EntityKind], [ExternalKey]);
GO


CREATE UNIQUE INDEX [IX_ExternalSource_StableKey] ON [v2].[ExternalSource] ([StableKey]);
GO


CREATE INDEX [IX_FollowUp_EpisodeId] ON [v2].[FollowUp] ([EpisodeId]);
GO


CREATE INDEX [IX_FollowUp_HealthRecordId] ON [v2].[FollowUp] ([HealthRecordId]);
GO


CREATE INDEX [IX_FollowUp_ResponsibleAccountId_State_DueAt] ON [v2].[FollowUp] ([ResponsibleAccountId], [State], [DueAt]);
GO


CREATE INDEX [IX_FollowUpEvent_ActorAccountId] ON [v2].[FollowUpEvent] ([ActorAccountId]);
GO


CREATE INDEX [IX_FollowUpEvent_FollowUpId] ON [v2].[FollowUpEvent] ([FollowUpId]);
GO


CREATE INDEX [IX_FormAnswer_EntryVersionId] ON [v2].[FormAnswer] ([EntryVersionId]);
GO


CREATE INDEX [IX_FormAnswer_FormItemId] ON [v2].[FormAnswer] ([FormItemId]);
GO


CREATE UNIQUE INDEX [IX_FormAnswer_ResponseVersionId_FormItemId] ON [v2].[FormAnswer] ([ResponseVersionId], [FormItemId]);
GO


CREATE UNIQUE INDEX [IX_FormDefinition_Code] ON [v2].[FormDefinition] ([Code]);
GO


CREATE INDEX [IX_FormItem_ConceptId] ON [v2].[FormItem] ([ConceptId]);
GO


CREATE UNIQUE INDEX [IX_FormItem_FormVersionId_Code] ON [v2].[FormItem] ([FormVersionId], [Code]);
GO


CREATE INDEX [IX_FormResponse_ActorAccountId] ON [v2].[FormResponse] ([ActorAccountId]);
GO


CREATE INDEX [IX_FormResponse_EpisodeId] ON [v2].[FormResponse] ([EpisodeId]);
GO


CREATE INDEX [IX_FormResponse_FormVersionId] ON [v2].[FormResponse] ([FormVersionId]);
GO


CREATE INDEX [IX_FormResponse_HealthRecordId] ON [v2].[FormResponse] ([HealthRecordId]);
GO


CREATE INDEX [IX_FormResponseVersion_ActorAccountId] ON [v2].[FormResponseVersion] ([ActorAccountId]);
GO


CREATE UNIQUE INDEX [IX_FormResponseVersion_ResponseId_Revision] ON [v2].[FormResponseVersion] ([ResponseId], [Revision]);
GO


CREATE UNIQUE INDEX [IX_FormVersion_DefinitionId_Revision] ON [v2].[FormVersion] ([DefinitionId], [Revision]);
GO


CREATE UNIQUE INDEX [IX_HealthRecord_PersonId] ON [v2].[HealthRecord] ([PersonId]);
GO


CREATE UNIQUE INDEX [IX_HealthRecord_PublicId] ON [v2].[HealthRecord] ([PublicId]);
GO


CREATE INDEX [IX_HospitalProfile_FallbackPhysicianAccountId] ON [v2].[HospitalProfile] ([FallbackPhysicianAccountId]);
GO


CREATE INDEX [IX_InternalAdmission_ActorAccountId] ON [v2].[InternalAdmission] ([ActorAccountId]);
GO


CREATE INDEX [IX_InternalAdmission_EpisodeId] ON [v2].[InternalAdmission] ([EpisodeId]);
GO


CREATE UNIQUE INDEX [IX_Location_Code] ON [v2].[Location] ([Code]);
GO


CREATE INDEX [IX_Location_ParentId] ON [v2].[Location] ([ParentId]);
GO


CREATE INDEX [IX_LoginChallenge_AccountId_CreatedAt] ON [v2].[LoginChallenge] ([AccountId], [CreatedAt]);
GO


CREATE UNIQUE INDEX [IX_LoginChallenge_PublicId] ON [v2].[LoginChallenge] ([PublicId]);
GO


CREATE UNIQUE INDEX [IX_MappingVersion_DatasetId_Revision] ON [v2].[MappingVersion] ([DatasetId], [Revision]);
GO


CREATE INDEX [IX_Observation_ConceptId] ON [v2].[Observation] ([ConceptId]);
GO


CREATE UNIQUE INDEX [IX_Observation_RecordEntryId] ON [v2].[Observation] ([RecordEntryId]);
GO


CREATE UNIQUE INDEX [IX_Organization_Code] ON [v2].[Organization] ([Code]);
GO


CREATE INDEX [IX_OutboxMessage_CompletedAt_DeadLetteredAt_Priority_AvailableAt] ON [v2].[OutboxMessage] ([CompletedAt], [DeadLetteredAt], [Priority], [AvailableAt]);
GO


CREATE UNIQUE INDEX [IX_OutboxMessage_EventId] ON [v2].[OutboxMessage] ([EventId]);
GO


CREATE UNIQUE INDEX [IX_PathwayDefinition_Code] ON [v2].[PathwayDefinition] ([Code]);
GO


CREATE UNIQUE INDEX [IX_PathwayProcess_PathwayVersionId_ProcessDefinitionVersionId] ON [v2].[PathwayProcess] ([PathwayVersionId], [ProcessDefinitionVersionId]);
GO


CREATE INDEX [IX_PathwayProcess_ProcessDefinitionVersionId] ON [v2].[PathwayProcess] ([ProcessDefinitionVersionId]);
GO


CREATE UNIQUE INDEX [IX_PathwayVersion_DefinitionId_Revision] ON [v2].[PathwayVersion] ([DefinitionId], [Revision]);
GO


CREATE INDEX [IX_Person_MergedIntoPersonId] ON [v2].[Person] ([MergedIntoPersonId]);
GO


CREATE INDEX [IX_Person_Mobile] ON [v2].[Person] ([Mobile]);
GO


CREATE UNIQUE INDEX [IX_Person_NationalId] ON [v2].[Person] ([NationalId]);
GO


CREATE UNIQUE INDEX [IX_Person_PublicId] ON [v2].[Person] ([PublicId]);
GO


CREATE UNIQUE INDEX [IX_PlannedStep_ProcessDefinitionVersionId_SortOrder] ON [v2].[PlannedStep] ([ProcessDefinitionVersionId], [SortOrder]);
GO


CREATE INDEX [IX_PlannedStep_ServiceId] ON [v2].[PlannedStep] ([ServiceId]);
GO


CREATE INDEX [IX_PlannedStep_StationId] ON [v2].[PlannedStep] ([StationId]);
GO


CREATE INDEX [IX_PriorUse_ActorAccountId] ON [v2].[PriorUse] ([ActorAccountId]);
GO


CREATE INDEX [IX_PriorUse_EntryVersionId] ON [v2].[PriorUse] ([EntryVersionId]);
GO


CREATE INDEX [IX_PriorUse_ResponseVersionId] ON [v2].[PriorUse] ([ResponseVersionId]);
GO


CREATE UNIQUE INDEX [IX_ProcessDefinition_Code] ON [v2].[ProcessDefinition] ([Code]);
GO


CREATE UNIQUE INDEX [IX_ProcessDefinitionVersion_DefinitionId_Revision] ON [v2].[ProcessDefinitionVersion] ([DefinitionId], [Revision]);
GO


CREATE INDEX [IX_ProcessInstance_DefinitionVersionId] ON [v2].[ProcessInstance] ([DefinitionVersionId]);
GO


CREATE INDEX [IX_ProcessInstance_EpisodeId] ON [v2].[ProcessInstance] ([EpisodeId]);
GO


CREATE INDEX [IX_ProcessInstance_ParentId_PersonId_EpisodeId] ON [v2].[ProcessInstance] ([ParentId], [PersonId], [EpisodeId]);
GO


CREATE UNIQUE INDEX [IX_ProcessInstance_PublicId] ON [v2].[ProcessInstance] ([PublicId]);
GO


CREATE UNIQUE INDEX [UX_Process_ActiveChild] ON [v2].[ProcessInstance] ([PersonId]) WHERE [IsActive] = 1 AND [ParentId] IS NOT NULL;
GO


CREATE UNIQUE INDEX [UX_Process_ActiveMain] ON [v2].[ProcessInstance] ([PersonId]) WHERE [IsActive] = 1 AND [ParentId] IS NULL;
GO


CREATE INDEX [IX_Publication_ActorAccountId] ON [v2].[Publication] ([ActorAccountId]);
GO


CREATE INDEX [IX_Publication_EntryVersionId] ON [v2].[Publication] ([EntryVersionId]);
GO


CREATE INDEX [IX_Publication_ReportVersionId] ON [v2].[Publication] ([ReportVersionId]);
GO


CREATE UNIQUE INDEX [IX_RawImport_DatasetId_ExternalIdentityId_ContentHash] ON [v2].[RawImport] ([DatasetId], [ExternalIdentityId], [ContentHash]);
GO


CREATE INDEX [IX_RawImport_ExternalIdentityId] ON [v2].[RawImport] ([ExternalIdentityId]);
GO


CREATE INDEX [IX_RawImport_MappingVersionId] ON [v2].[RawImport] ([MappingVersionId]);
GO


CREATE INDEX [IX_RecordEntry_EpisodeId] ON [v2].[RecordEntry] ([EpisodeId]);
GO


CREATE INDEX [IX_RecordEntry_HealthRecordId] ON [v2].[RecordEntry] ([HealthRecordId]);
GO


CREATE INDEX [IX_RecordGrant_AccountId_HealthRecordId_State] ON [v2].[RecordGrant] ([AccountId], [HealthRecordId], [State]);
GO


CREATE INDEX [IX_RecordGrant_ApprovedByAccountId] ON [v2].[RecordGrant] ([ApprovedByAccountId]);
GO


CREATE INDEX [IX_RecordGrant_HealthRecordId] ON [v2].[RecordGrant] ([HealthRecordId]);
GO


CREATE INDEX [IX_ReportDelivery_ReportVersionId] ON [v2].[ReportDelivery] ([ReportVersionId]);
GO


CREATE INDEX [IX_ReportItem_EntryVersionId] ON [v2].[ReportItem] ([EntryVersionId]);
GO


CREATE UNIQUE INDEX [IX_ReportItem_ReportVersionId_EntryVersionId] ON [v2].[ReportItem] ([ReportVersionId], [EntryVersionId]);
GO


CREATE UNIQUE INDEX [IX_ReportTemplateVersion_Code_Revision] ON [v2].[ReportTemplateVersion] ([Code], [Revision]);
GO


CREATE INDEX [IX_ReportVersion_EpisodeId] ON [v2].[ReportVersion] ([EpisodeId]);
GO


CREATE INDEX [IX_ReportVersion_HealthRecordId] ON [v2].[ReportVersion] ([HealthRecordId]);
GO


CREATE INDEX [IX_ReportVersion_PhysicianAccountId] ON [v2].[ReportVersion] ([PhysicianAccountId]);
GO


CREATE INDEX [IX_ReportVersion_PreviousReportVersionId] ON [v2].[ReportVersion] ([PreviousReportVersionId]);
GO


CREATE UNIQUE INDEX [IX_ReportVersion_PublicId] ON [v2].[ReportVersion] ([PublicId]);
GO


CREATE INDEX [IX_ReportVersion_TemplateVersionId] ON [v2].[ReportVersion] ([TemplateVersionId]);
GO


CREATE INDEX [IX_ResponsibilityAssignment_AccountId] ON [v2].[ResponsibilityAssignment] ([AccountId]);
GO


CREATE INDEX [IX_ResponsibilityAssignment_EpisodeId] ON [v2].[ResponsibilityAssignment] ([EpisodeId]);
GO


CREATE INDEX [IX_ResponsibilityAssignment_FollowUpId] ON [v2].[ResponsibilityAssignment] ([FollowUpId]);
GO


CREATE INDEX [IX_ResponsibilityAssignment_ReportVersionId] ON [v2].[ResponsibilityAssignment] ([ReportVersionId]);
GO


CREATE INDEX [IX_RoleAssignment_AccountId_Role_ContractId] ON [v2].[RoleAssignment] ([AccountId], [Role], [ContractId]);
GO


CREATE INDEX [IX_RoleAssignment_ContractId] ON [v2].[RoleAssignment] ([ContractId]);
GO


CREATE UNIQUE INDEX [IX_Service_Code] ON [v2].[Service] ([Code]);
GO


CREATE UNIQUE INDEX [IX_ServiceUnit_Code] ON [v2].[ServiceUnit] ([Code]);
GO


CREATE INDEX [IX_Session_AccountId] ON [v2].[Session] ([AccountId]);
GO


CREATE UNIQUE INDEX [IX_Session_TokenHash] ON [v2].[Session] ([TokenHash]);
GO


CREATE UNIQUE INDEX [IX_Station_Code] ON [v2].[Station] ([Code]);
GO


CREATE INDEX [IX_Station_LocationId] ON [v2].[Station] ([LocationId]);
GO


CREATE INDEX [IX_Station_UnitId] ON [v2].[Station] ([UnitId]);
GO


CREATE INDEX [IX_StationService_ServiceId] ON [v2].[StationService] ([ServiceId]);
GO


CREATE UNIQUE INDEX [IX_StationService_StationId_ServiceId] ON [v2].[StationService] ([StationId], [ServiceId]);
GO


CREATE INDEX [IX_StepAttempt_EpisodeStepId] ON [v2].[StepAttempt] ([EpisodeStepId]);
GO


CREATE UNIQUE INDEX [IX_StepAttempt_PersonId] ON [v2].[StepAttempt] ([PersonId]) WHERE [IsActive] = 1;
GO


CREATE INDEX [IX_StepAttempt_ProcessInstanceId] ON [v2].[StepAttempt] ([ProcessInstanceId]);
GO


CREATE INDEX [IX_StepAttempt_StationId] ON [v2].[StepAttempt] ([StationId]);
GO


CREATE INDEX [IX_StepDependency_DependsOnStepId] ON [v2].[StepDependency] ([DependsOnStepId]);
GO


CREATE UNIQUE INDEX [IX_StepDependency_StepId_DependsOnStepId] ON [v2].[StepDependency] ([StepId], [DependsOnStepId]);
GO


CREATE INDEX [IX_StepForm_FormVersionId] ON [v2].[StepForm] ([FormVersionId]);
GO


CREATE UNIQUE INDEX [IX_StepForm_PlannedStepId_FormVersionId] ON [v2].[StepForm] ([PlannedStepId], [FormVersionId]);
GO


CREATE INDEX [IX_WorkflowEvent_ActorAccountId] ON [v2].[WorkflowEvent] ([ActorAccountId]);
GO


CREATE INDEX [IX_WorkflowEvent_ProcessInstanceId_OccurredAt] ON [v2].[WorkflowEvent] ([ProcessInstanceId], [OccurredAt]);
GO


CREATE INDEX [IX_WorkflowEvent_StepAttemptId] ON [v2].[WorkflowEvent] ([StepAttemptId]);
GO
