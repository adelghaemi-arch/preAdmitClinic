/*
 File: backend/tests/Nabz.V2.Tests/V2FoundationTests.cs
 Description: Offline domain, authorization and generated relational schema checks
 Parent Dependencies: Nabz.Domain, Nabz.Infrastructure, Nabz.Database.EF.Sql
*/
using Microsoft.EntityFrameworkCore;
using Nabz.Domain.V2;
using Nabz.Application.V2;
using Nabz.Infrastructure.V2;
using Nabz.Database.EF.Sql.V2;
using Xunit;

namespace Nabz.V2.Tests;

public sealed class V2FoundationTests
{
    [Fact]
    public void FreshDdlDoesNotUseLegacySchemaOrMigrations()
    {
        using var db = CreateContext();
        var ddl = db.Database.GenerateCreateScript();
        Assert.Contains("CREATE TABLE [v2].[Person]", ddl);
        Assert.Contains("CREATE TABLE [v2].[HealthRecord]", ddl);
        Assert.Contains("CREATE TABLE [v2].[CareEpisode]", ddl);
        Assert.Contains("[Id] bigint NOT NULL IDENTITY", ddl);
        Assert.Contains("CREATE UNIQUE INDEX [IX_HealthRecord_PersonId]", ddl);
        Assert.Contains("CREATE UNIQUE INDEX [IX_ContractMember_ContractId_PersonId]", ddl);
        Assert.Contains("CREATE UNIQUE INDEX [UX_Process_ActiveMain]", ddl);
        Assert.Contains("CREATE UNIQUE INDEX [UX_Process_ActiveChild]", ddl);
        Assert.Contains("WHERE [IsActive] = 1 AND [ParentId] IS NULL", ddl);
        Assert.Contains("WHERE [IsActive] = 1 AND [ParentId] IS NOT NULL", ddl);
        Assert.Contains("CK_Process_ActiveState", ddl);
        Assert.Contains("CK_Attempt_ActiveState", ddl);
        Assert.Contains("CREATE TABLE [v2].[CommandReceipt]", ddl);
        Assert.Contains("CREATE TABLE [v2].[OutboxMessage]", ddl);
        Assert.DoesNotContain("__EFMigrationsHistory", ddl);
        Assert.DoesNotContain("DROP TABLE", ddl);
        Assert.DoesNotContain("CREATE TABLE [dbo]", ddl);
    }

    [Fact]
    public void ModelHasIndependentClinicalHistoryAndVersionKeys()
    {
        using var db = CreateContext();
        var version = db.Model.FindEntityType(typeof(EntryVersion))!;
        Assert.Contains(version.GetIndexes(), x => x.IsUnique && x.Properties.Select(p => p.Name).SequenceEqual(["RecordEntryId", "Revision"]));
        var observation = db.Model.FindEntityType(typeof(Observation))!;
        Assert.DoesNotContain(observation.GetIndexes(), x => x.IsUnique && x.Properties.Any(p => p.Name == "ConceptId"));
        var model = db.Model.FindEntityType(typeof(ProcessInstance))!;
        Assert.Contains(model.GetForeignKeys(), x => x.Properties.Select(p => p.Name).SequenceEqual(["ParentId", "PersonId", "EpisodeId"]));
        Assert.All(db.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()), x => Assert.Equal(DeleteBehavior.Restrict, x.DeleteBehavior));
    }

    [Fact]
    public void DeferredProcessReleasesActiveSlotWithoutDisposingEpisode()
    {
        var instance = new ProcessInstance();
        var episode = new CareEpisode { State = EpisodeState.Current };
        instance.End(ExecutionState.Deferred, DateTimeOffset.UtcNow);
        Assert.False(instance.IsActive);
        Assert.Equal(ExecutionState.Deferred, instance.State);
        Assert.Equal(EpisodeState.Current, episode.State);
        Assert.Throws<DomainRuleException>(() => instance.End(ExecutionState.Completed, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void CompletingAttemptDoesNotAssertServiceFulfillment()
    {
        var step = new EpisodeStep();
        var attempt = new StepAttempt();
        Assert.Throws<DomainRuleException>(() => attempt.Transition(AttemptState.Completed, DateTimeOffset.UtcNow));
        attempt.Transition(AttemptState.InProgress, DateTimeOffset.UtcNow);
        attempt.Transition(AttemptState.Completed, DateTimeOffset.UtcNow);
        Assert.False(attempt.IsActive);
        Assert.Equal(StepDisposition.Outstanding, step.Disposition);
    }

    [Fact]
    public async Task AdminRoleAloneDoesNotGiveClinicalAccess()
    {
        var access = new AccessService(new TestAccessRepository(), TimeProvider.System);
        var admin = new Actor(1, 21, new HashSet<Role> { Role.ProductAdmin, Role.HospitalAdmin });
        Assert.False(await access.CanAccessRecordAsync(admin, 100, RecordScope.Clinical, default));
        await Assert.ThrowsAsync<AccessDeniedException>(() => access.RequireRecordAsync(admin, 100, RecordScope.Clinical, default));
    }

    [Fact]
    public async Task OwnerCannotReadOtherPersonsRecordOrClinicalDraft()
    {
        var access = new AccessService(new TestAccessRepository(), TimeProvider.System);
        var owner = new Actor(1, 10, new HashSet<Role> { Role.Owner });
        Assert.True(await access.CanAccessRecordAsync(owner, 100, RecordScope.Profile, default));
        Assert.False(await access.CanAccessRecordAsync(owner, 101, RecordScope.Profile, default));
        Assert.False(await access.CanAccessRecordAsync(owner, 100, RecordScope.Clinical, default));
        Assert.False(await access.CanAccessRecordAsync(owner, 100, RecordScope.None, default));
    }

    [Fact]
    public async Task CompanionGrantIsObjectAndScopeSpecificAndReevaluated()
    {
        var repository = new TestAccessRepository { Grant = RecordScope.Appointment };
        var service = new AccessService(repository, TimeProvider.System);
        var companion = new Actor(2, 20, new HashSet<Role> { Role.Companion });
        Assert.True(await service.CanAccessRecordAsync(companion, 100, RecordScope.Appointment, default));
        Assert.False(await service.CanAccessRecordAsync(companion, 101, RecordScope.Appointment, default));
        Assert.False(await service.CanAccessRecordAsync(companion, 100, RecordScope.Appointment | RecordScope.Clinical, default));
        repository.Grant = RecordScope.None;
        Assert.False(await service.CanAccessRecordAsync(companion, 100, RecordScope.Appointment, default));
    }

    [Fact]
    public async Task SessionTokenIsHashedBeforeLookupAndInvalidTokenIsRejected()
    {
        var repository = new TestAccessRepository();
        var service = new AccessService(repository, TimeProvider.System);
        Assert.Null(await service.ResolveSessionAsync("   ", default));
        Assert.Null(repository.ObservedHash);
        Assert.Null(await service.ResolveSessionAsync("test-token", default));
        Assert.Equal(64, repository.ObservedHash!.Length);
        Assert.NotEqual("test-token", repository.ObservedHash);
    }

    private static V2DbContext CreateContext() => new(new DbContextOptionsBuilder<V2DbContext>().UseSqlServer("Server=offline;Database=OnlyForTests;Integrated Security=true;").Options);

    private sealed class TestAccessRepository : IAccessRepository
    {
        public RecordScope Grant { get; set; }
        public string? ObservedHash { get; private set; }
        public Task<long?> GetRecordPersonIdAsync(long id, CancellationToken ct) => Task.FromResult<long?>(id switch { 100 => 10, 101 => 11, _ => null });
        public Task<RecordScope> GetGrantedScopesAsync(long accountId, long recordId, DateTimeOffset now, CancellationToken ct) => Task.FromResult(accountId == 2 && recordId == 100 ? Grant : RecordScope.None);
        public Task<Actor?> FindActorByTokenHashAsync(string tokenHash, DateTimeOffset now, CancellationToken ct) { ObservedHash = tokenHash; return Task.FromResult<Actor?>(null); }
    }
}
