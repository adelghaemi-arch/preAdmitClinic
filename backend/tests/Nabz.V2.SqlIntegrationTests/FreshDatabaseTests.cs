/*
 File: backend/tests/Nabz.V2.SqlIntegrationTests/FreshDatabaseTests.cs
 Description: Fresh SQL DDL, database constraints, workflow contention and real authorization persistence
 Parent Dependencies: Nabz.Domain, Nabz.Application, Nabz.Database.EF.Sql, Nabz.Infrastructure
*/
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Nabz.Application.V2;
using Nabz.Database.EF.Sql.V2;
using Nabz.Domain.V2;
using Nabz.Infrastructure.V2;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace Nabz.V2.SqlIntegrationTests;

public sealed class FreshDatabaseTests
{
    [Fact]
    public async Task FreshSchemaEnforcesIdentityActiveSlotsConsentAndSessionRevocation()
    {
        var connectionString = await CreateDisposableDatabaseAsync();
        var options = new DbContextOptionsBuilder<V2DbContext>().UseSqlServer(connectionString).Options;
        await using var db = new V2DbContext(options);
        await ApplyCreateOnlySchemaAsync(db, connectionString);
        var now = DateTimeOffset.UtcNow;

        // همه اشخاص ساختگی‌اند و تنها در کانتینر SQL موقت آزمون ساخته می‌شوند.
        var person = new Person { NationalId = "0000000001", FirstName = "Fixture", LastName = "Owner", Mobile = "09000000001" };
        var companion = new Person { NationalId = "0000000002", FirstName = "Fixture", LastName = "Companion", Mobile = person.Mobile };
        var physician = new Person { NationalId = "0000000003", FirstName = "Fixture", LastName = "Physician", Mobile = "09000000003" };
        db.AddRange(person, companion, physician);
        await db.SaveChangesAsync();

        var record = new HealthRecord { PersonId = person.Id };
        var ownerAccount = new Account { PersonId = person.Id };
        var companionAccount = new Account { PersonId = companion.Id };
        var physicianAccount = new Account { PersonId = physician.Id };
        var pathwayDef = new PathwayDefinition { Code = "FIXTURE", Title = "Fixture pathway" };
        var processDef = new ProcessDefinition { Code = "FIXTURE-PRE", Kind = ProcessKind.PreAdmission };
        db.AddRange(record, ownerAccount, companionAccount, physicianAccount, pathwayDef, processDef);
        await db.SaveChangesAsync();

        var pathway = new PathwayVersion { DefinitionId = pathwayDef.Id, Revision = 1, PublishedAt = now };
        var definition = new ProcessDefinitionVersion { DefinitionId = processDef.Id, Revision = 1, PublishedAt = now };
        db.AddRange(pathway, definition);
        db.AddRange(new RoleAssignment { AccountId = ownerAccount.Id, Role = Role.Owner },
            new RoleAssignment { AccountId = companionAccount.Id, Role = Role.Companion },
            new RoleAssignment { AccountId = physicianAccount.Id, Role = Role.Clinician });
        await db.SaveChangesAsync();

        var episode = new CareEpisode { HealthRecordId = record.Id, PathwayVersionId = pathway.Id, ResponsibleAccountId = physicianAccount.Id };
        db.Add(episode);
        db.Add(new PathwayProcess { PathwayVersionId = pathway.Id, ProcessDefinitionVersionId = definition.Id });
        const string fixtureToken = "fixture-token-not-a-production-credential";
        var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fixtureToken)));
        db.Add(new Session { AccountId = ownerAccount.Id, TokenHash = tokenHash, ExpiresAt = now.AddHours(1) });
        await db.SaveChangesAsync();

        // داده تکراری حتی با دور زدن Service در SQL رد می‌شود.
        await using (var duplicate = new V2DbContext(options))
        {
            duplicate.Add(new HealthRecord { PersonId = person.Id });
            await Assert.ThrowsAsync<DbUpdateException>(() => duplicate.SaveChangesAsync());
        }
        await using (var duplicate = new V2DbContext(options))
        {
            duplicate.Add(new Account { PersonId = person.Id, IsActive = true });
            await Assert.ThrowsAsync<DbUpdateException>(() => duplicate.SaveChangesAsync());
        }

        var owner = new Actor(ownerAccount.Id, person.Id, new HashSet<Role> { Role.Owner });
        var companionActor = new Actor(companionAccount.Id, companion.Id, new HashSet<Role> { Role.Companion });
        var physicianActor = new Actor(physicianAccount.Id, physician.Id, new HashSet<Role> { Role.Clinician });
        var repository = new V2Repositories(db);
        var access = new AccessService(repository, TimeProvider.System);
        var administration = new AccountAccessService(new V2AccountAccessRepository(db), repository, repository,
            new CommandExecution(repository, repository), TimeProvider.System);
        Assert.NotNull(await access.ResolveSessionAsync(fixtureToken, default));
        Assert.False(await access.CanAccessRecordAsync(companionActor, record.Id, RecordScope.Appointment, default));
        Assert.True(await access.CanAccessRecordAsync(physicianActor, record.Id, RecordScope.Clinical, default));

        var consentId = Guid.NewGuid();
        var grant = new GrantCompanionCommand(consentId, record.PublicId, companionAccount.PublicId, RecordScope.Appointment, now.AddMinutes(30));
        var firstGrant = await administration.GrantAsync(owner, grant, default);
        var replay = await administration.GrantAsync(owner, grant, default);
        Assert.False(firstGrant.IsReplay);
        Assert.True(replay.IsReplay);
        Assert.True(await access.CanAccessRecordAsync(companionActor, record.Id, RecordScope.Appointment, default));
        Assert.False(await access.CanAccessRecordAsync(companionActor, record.Id, RecordScope.Clinical, default));
        Assert.Equal(1, await db.Set<RecordGrant>().CountAsync(r => r.HealthRecordId == record.Id && r.State == GrantState.Active));
        await administration.RevokeAsync(owner, new(Guid.NewGuid(), record.PublicId, companionAccount.PublicId), default);
        Assert.False(await access.CanAccessRecordAsync(companionActor, record.Id, RecordScope.Appointment, default));
        Assert.Equal(1, await db.Set<RecordGrant>().CountAsync(r => r.HealthRecordId == record.Id && r.State == GrantState.Revoked));

        // دو درخواست مستقل با دو context و transaction، جایگاه فعال مشترک را رقابت می‌کنند.
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<string> StartAsync()
        {
            await using var concurrent = new V2DbContext(options);
            var repos = new V2Repositories(concurrent);
            var service = new WorkflowService(repos, repos, new AccessService(repos, TimeProvider.System), repos, repos,
                new CommandExecution(repos, repos), TimeProvider.System);
            await gate.Task;
            try
            {
                await service.StartAsync(owner, new(Guid.NewGuid(), episode.PublicId, definition.Id, null), default);
                return "committed";
            }
            catch (ConflictException) { return "conflict"; }
        }
        var a = StartAsync();
        var b = StartAsync();
        gate.SetResult(true);
        var attempts = await Task.WhenAll(a, b);
        Assert.Single(attempts.Where(x => x == "committed"));
        Assert.Single(attempts.Where(x => x == "conflict"));
        Assert.Equal(1, await db.Set<ProcessInstance>().CountAsync(x => x.PersonId == person.Id && x.IsActive));
        Assert.Equal(1, await db.Set<OutboxMessage>().CountAsync(x => x.Kind == "ProcessStarted"));
        Assert.Equal(1, await db.Set<AuditEvent>().CountAsync(x => x.Action == "process_started"));

        await administration.LogoutAsync(owner, fixtureToken, default);
        Assert.Null(await access.ResolveSessionAsync(fixtureToken, default));
        Assert.Equal(1, await db.Set<AuditEvent>().CountAsync(x => x.Action == "session_revoked"));
    }

    private static async Task<string> CreateDisposableDatabaseAsync()
    {
        // این آزمون به دیتابیس عادی یا محیط توسعه دست نمی‌زند؛ فقط SQL موقت همان runner.
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true" ||
            Environment.GetEnvironmentVariable("PREADMIT_V2_SQL_TEST_MODE") != "disposable-ci")
            throw new InvalidOperationException("Run SQL integration tests only in the explicit disposable CI container.");
        var cs = Environment.GetEnvironmentVariable("PREADMIT_V2_SQL_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(cs)) throw new InvalidOperationException("Disposable CI connection is required.");
        var target = new SqlConnectionStringBuilder(cs);
        var name = target.InitialCatalog;
        if (!Regex.IsMatch(name, @"\APreAdmitV2_Test_[0-9]+_[0-9]+\z") ||
            !string.Equals(target.DataSource, "localhost,1433", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("SQL test target is not a permitted disposable container database.");

        var master = new SqlConnectionStringBuilder(target.ConnectionString) { InitialCatalog = "master", ConnectTimeout = 5 };
        await using var connection = new SqlConnection(master.ConnectionString);
        var ready = false;
        for (var attempt = 0; attempt < 30; attempt++)
        {
            try { await connection.OpenAsync(); ready = true; break; }
            catch (SqlException) { await Task.Delay(TimeSpan.FromSeconds(2)); }
        }
        if (!ready) throw new InvalidOperationException("Disposable SQL Server did not become ready.");
        await using var existing = new SqlCommand("SELECT DB_ID(@name);", connection);
        existing.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = name;
        var found = await existing.ExecuteScalarAsync();
        if (found is not null && found != DBNull.Value) throw new InvalidOperationException("Test database must not already exist.");
        // نام فقط پس از اعتبارسنجی regex فوق به عنوان شناسه SQL استفاده می‌شود.
        await using var create = new SqlCommand($"CREATE DATABASE [{name}];", connection);
        await create.ExecuteNonQueryAsync();
        return target.ConnectionString;
    }

    private static async Task ApplyCreateOnlySchemaAsync(V2DbContext db, string cs)
    {
        var ddl = db.Database.GenerateCreateScript();
        Assert.DoesNotContain("__EFMigrationsHistory", ddl);
        Assert.DoesNotContain("DROP TABLE", ddl);
        await using var connection = new SqlConnection(cs);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);
        foreach (var batch in Regex.Split(ddl, @"(?im)^\s*GO\s*$").Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            await using var command = new SqlCommand(batch, connection, transaction) { CommandTimeout = 120 };
            await command.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
    }
}
