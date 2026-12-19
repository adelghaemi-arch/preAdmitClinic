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
        var bootstrapRepos = new V2Repositories(db);
        var bootstrap = new BootstrapService(new V2BootstrapRepository(db), bootstrapRepos, bootstrapRepos, TimeProvider.System);
        var setup = new BootstrapCommand("Fixture hospital",
            new("1234567814", "Fixture", "Platform", "09000000008", "FIXTURE-PLATFORM"),
            new("1234567822", "Fixture", "Admin", "09000000008", "FIXTURE-ADMIN"),
            new("1234567830", "Fixture", "Fallback", "09000000009", "FIXTURE-FALLBACK"));
        var installed = await bootstrap.InitializeAsync(setup, default);
        Assert.Equal(3, installed.Invitations.Count);
        Assert.Equal(3, installed.Invitations.Select(i => i.ActivationCode).Distinct().Count());
        var profile = await db.Set<HospitalProfile>().AsNoTracking().SingleAsync();
        Assert.True(await new V2AccountAccessRepository(db).HasActiveRoleAsync(profile.FallbackPhysicianAccountId, Role.Clinician, now, default));
        Assert.Equal(3, await db.Set<HealthRecord>().CountAsync());
        await Assert.ThrowsAsync<ConflictException>(() => bootstrap.InitializeAsync(setup, default));
        Assert.Equal(3, await db.Set<Account>().CountAsync());

        // همه اشخاص ساختگی‌اند و تنها در کانتینر SQL موقت آزمون ساخته می‌شوند.
        var person = new Person { NationalId = "1234567891", FirstName = "Fixture", LastName = "Owner", Mobile = "09000000001" };
        var companion = new Person { NationalId = "1234567881", FirstName = "Fixture", LastName = "Companion", Mobile = person.Mobile };
        var physician = new Person { NationalId = "1234567873", FirstName = "Fixture", LastName = "Physician", Mobile = "09000000003" };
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

        var selection = new RecordSelectionService(new V2RecordSelectionRepository(db), TimeProvider.System);
        var ownSelection = await selection.ListAsync(owner, 1, 25, default);
        Assert.Single(ownSelection.Items);
        Assert.Equal(record.PublicId, ownSelection.Items[0].RecordId);
        Assert.True(ownSelection.Items[0].CanViewProfile);
        Assert.Empty((await selection.ListAsync(companionActor, 1, 25, default)).Items);
        Assert.Empty((await selection.ListAsync(physicianActor, 1, 25, default)).Items);
        var consentId = Guid.NewGuid();
        var grant = new GrantCompanionCommand(consentId, record.PublicId, companionAccount.PublicId, RecordScope.Appointment, now.AddMinutes(30));
        var firstGrant = await administration.GrantAsync(owner, grant, default);
        var replay = await administration.GrantAsync(owner, grant, default);
        Assert.False(firstGrant.IsReplay);
        Assert.True(replay.IsReplay);
        Assert.True(await access.CanAccessRecordAsync(companionActor, record.Id, RecordScope.Appointment, default));
        var consentSelection = await selection.ListAsync(companionActor, 1, 25, default);
        Assert.Single(consentSelection.Items);
        Assert.Equal(record.PublicId, consentSelection.Items[0].RecordId);
        Assert.False(consentSelection.Items[0].CanViewProfile);
        Assert.Null(consentSelection.Items[0].FirstName);
        Assert.Null(consentSelection.Items[0].LastName);
        Assert.False((await selection.SelectAsync(companionActor, record.PublicId, default)).CanViewProfile);
        Assert.False(await access.CanAccessRecordAsync(companionActor, record.Id, RecordScope.Clinical, default));
        Assert.Equal(1, await db.Set<RecordGrant>().CountAsync(r => r.HealthRecordId == record.Id && r.State == GrantState.Active));
        await administration.RevokeAsync(owner, new(Guid.NewGuid(), record.PublicId, companionAccount.PublicId), default);
        Assert.False(await access.CanAccessRecordAsync(companionActor, record.Id, RecordScope.Appointment, default));
        Assert.Equal(1, await db.Set<RecordGrant>().CountAsync(r => r.HealthRecordId == record.Id && r.State == GrantState.Revoked));
        await Assert.ThrowsAsync<AccessDeniedException>(() => selection.SelectAsync(companionActor, record.PublicId, default));
        Assert.Empty((await selection.ListAsync(companionActor, 1, 25, default)).Items);

        // حضور و خروج واقعی مستقل از آغاز دوره، نوبت و پذیرش داخلی هستند.
        db.Add(new RoleAssignment { AccountId = physicianAccount.Id, Role = Role.Reception });
        await db.SaveChangesAsync();
        var receptionist = new Actor(physicianAccount.Id, physician.Id, new HashSet<Role> { Role.Reception });
        var attendanceService = new AttendanceService(new V2AttendanceRepository(db), new V2AccountAccessRepository(db),
            repository, repository, new CommandExecution(repository, repository), TimeProvider.System);
        var arrival = new RecordAttendanceCommand(Guid.NewGuid(), episode.PublicId, null, false);
        await Assert.ThrowsAsync<AccessDeniedException>(() => attendanceService.RecordAsync(owner, arrival, default));
        var visit = await attendanceService.RecordAsync(receptionist, arrival, default);
        Assert.Null(visit.Value.AppointmentId);
        Assert.False(visit.IsReplay);
        Assert.True((await attendanceService.RecordAsync(receptionist, arrival, default)).IsReplay);
        await Assert.ThrowsAsync<ConflictException>(() =>
            attendanceService.RecordAsync(receptionist, new(Guid.NewGuid(), episode.PublicId, null, false), default));
        await attendanceService.RecordAsync(receptionist, new(Guid.NewGuid(), episode.PublicId, null, true), default);
        Assert.Equal(0, await db.Set<Appointment>().CountAsync());
        Assert.Equal(0, await db.Set<InternalAdmission>().CountAsync());
        Assert.Equal(EpisodeState.NotStarted, (await db.Set<CareEpisode>().AsNoTracking().SingleAsync(x => x.Id == episode.Id)).State);

        var appointment = new Appointment { EpisodeId = episode.Id, ScheduledAt = now.AddHours(1), State = AppointmentState.Booked };
        db.Add(appointment); await db.SaveChangesAsync();
        var bookedVisit = await attendanceService.RecordAsync(receptionist, new(Guid.NewGuid(), episode.PublicId, appointment.Id, false), default);
        Assert.Equal(appointment.Id, bookedVisit.Value.AppointmentId);
        Assert.Equal(AppointmentState.Attended, (await db.Set<Appointment>().AsNoTracking().SingleAsync(x => x.Id == appointment.Id)).State);
        var exit = await attendanceService.RecordAsync(receptionist, new(Guid.NewGuid(), episode.PublicId, null, true), default);
        Assert.Equal(appointment.Id, exit.Value.AppointmentId);
        Assert.Equal(4, await db.Set<AttendanceEvent>().CountAsync(x => x.EpisodeId == episode.Id));
        Assert.Equal(0, await db.Set<ProcessInstance>().CountAsync());
        Assert.Equal(0, await db.Set<InternalAdmission>().CountAsync());
        Assert.Equal(EpisodeState.NotStarted, (await db.Set<CareEpisode>().AsNoTracking().SingleAsync(x => x.Id == episode.Id)).State);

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
        Assert.Single(attempts, x => x == "committed");
        Assert.Single(attempts, x => x == "conflict");
        Assert.Equal(1, await db.Set<ProcessInstance>().CountAsync(x => x.PersonId == person.Id && x.IsActive));
        Assert.Equal(1, await db.Set<OutboxMessage>().CountAsync(x => x.Kind == "ProcessStarted"));
        Assert.Equal(1, await db.Set<AuditEvent>().CountAsync(x => x.Action == "process_started"));

        await administration.LogoutAsync(owner, fixtureToken, default);
        Assert.Null(await access.ResolveSessionAsync(fixtureToken, default));
        Assert.Equal(1, await db.Set<AuditEvent>().CountAsync(x => x.Action == "session_revoked"));

        // هم‌زمانی موبایل مشترک حتی با داشتن دعوت و OTP شخص دیگر مجوز ورود به آن حساب نیست.
        var administratorId = installed.Invitations.Single(i => i.Role == Role.HospitalAdmin).AccountId;
        var administratorAccount = await db.Set<Account>().AsNoTracking().SingleAsync(x => x.PublicId == administratorId);
        var administrator = new Actor(administratorAccount.Id, administratorAccount.PersonId, new HashSet<Role> { Role.HospitalAdmin });
        var testClock = new FixtureClock(now);
        var sms = new FixtureOtpDelivery();
        var auth = new AuthenticationService(new V2AuthenticationRepository(db), new V2AccountAccessRepository(db),
            repository, repository, new CommandExecution(repository, repository), testClock,
            new AuthenticationCrypto(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))), sms);
        var invitationCommand = new InviteAccountCommand(Guid.NewGuid(), ownerAccount.PublicId, "FIXTURE-VERIFY-1");
        await Assert.ThrowsAsync<AccessDeniedException>(() => auth.InviteAsync(owner, invitationCommand, default));
        var invitation = await auth.InviteAsync(administrator, invitationCommand, default);
        Assert.NotNull(invitation.ActivationCode);
        var inviteReplay = await auth.InviteAsync(administrator, invitationCommand, default);
        Assert.True(inviteReplay.IsReplay);
        Assert.Null(inviteReplay.ActivationCode);
        var companionInvitation = await auth.InviteAsync(administrator, new(Guid.NewGuid(), companionAccount.PublicId, "FIXTURE-VERIFY-2"), default);
        Assert.NotEqual(invitation.ActivationCode, companionInvitation.ActivationCode);
        await Assert.ThrowsAsync<AuthenticationRejectedException>(() =>
            auth.StartAsync(new(companion.NationalId, invitation.ActivationCode!, LoginMode.Activation), default));
        Assert.Equal(0, sms.Count);
        var activated = await auth.StartAsync(new(person.NationalId, invitation.ActivationCode!, LoginMode.Activation), default);
        Assert.Equal(person.Mobile, sms.Mobile);
        Assert.Equal(1, sms.Count);
        var incorrect = sms.Code == "000000" ? "000001" : "000000";
        await Assert.ThrowsAsync<AuthenticationRejectedException>(() =>
            auth.FinishAsync(new(activated.ChallengeId, incorrect, "Fixture-password-123"), default));
        var issued = await auth.FinishAsync(new(activated.ChallengeId, sms.Code!, "Fixture-password-123"), default);
        var resolved = await access.ResolveSessionAsync(issued.Token, default);
        Assert.NotNull(resolved); Assert.Equal(owner.AccountId, resolved!.AccountId);
        await Assert.ThrowsAsync<AuthenticationRejectedException>(() =>
            auth.FinishAsync(new(activated.ChallengeId, sms.Code!, "Fixture-password-123"), default));
        await Assert.ThrowsAsync<ConflictException>(() =>
            auth.InviteAsync(administrator, new(Guid.NewGuid(), ownerAccount.PublicId, "FIXTURE-VERIFY-3"), default));
        var receipts = await db.Set<CommandReceipt>().Select(x => x.ResultJson).ToListAsync();
        Assert.All(receipts, x => Assert.DoesNotContain(invitation.ActivationCode!, x));
        Assert.All(receipts, x => Assert.DoesNotContain(issued.Token, x));
        var credentials = await db.Set<AccountCredential>().AsNoTracking().ToListAsync();
        Assert.Null(credentials.Single(x => x.AccountId == ownerAccount.Id).ActivationHash);
        Assert.NotEqual("Fixture-password-123", credentials.Single(x => x.AccountId == ownerAccount.Id).PasswordHash);
        await Assert.ThrowsAsync<AuthenticationRejectedException>(() =>
            auth.StartAsync(new(companion.NationalId, "Fixture-password-123", LoginMode.Password), default));

        testClock.Advance(TimeSpan.FromMinutes(2));
        var normal = await auth.StartAsync(new(person.NationalId, "Fixture-password-123", LoginMode.Password), default);
        var wrong = sms.Code == "000000" ? "000001" : "000000";
        for (var i = 0; i < 5; i++)
            await Assert.ThrowsAsync<AuthenticationRejectedException>(() => auth.FinishAsync(new(normal.ChallengeId, wrong, null), default));
        await Assert.ThrowsAsync<AuthenticationRejectedException>(() => auth.FinishAsync(new(normal.ChallengeId, sms.Code!, null), default));
        Assert.Equal(5, (await db.Set<LoginChallenge>().AsNoTracking().SingleAsync(x => x.PublicId == normal.ChallengeId)).FailedAttempts);

        testClock.Advance(TimeSpan.FromMinutes(2));
        sms.Accept = false;
        await Assert.ThrowsAsync<AuthenticationUnavailableException>(() =>
            auth.StartAsync(new(person.NationalId, "Fixture-password-123", LoginMode.Password), default));
        Assert.Equal(0, await db.Set<LoginChallenge>().CountAsync(x => x.DeliveredAt == null && x.ConsumedAt == null));
        await administration.LogoutAsync(owner, issued.Token, default);
        Assert.Null(await access.ResolveSessionAsync(issued.Token, default));
    }

    private sealed class FixtureClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset current = now;
        public override DateTimeOffset GetUtcNow() => current;
        public void Advance(TimeSpan span) => current += span;
    }

    private sealed class FixtureOtpDelivery : IOtpDelivery
    {
        public bool IsConfigured => true;
        public bool Accept { get; set; } = true;
        public int Count { get; private set; }
        public string? Mobile { get; private set; }
        public string? Code { get; private set; }
        public Task<bool> SendAsync(string registeredMobile, string code, CancellationToken ct)
        {
            Count++; Mobile = registeredMobile; Code = code;
            return Task.FromResult(Accept);
        }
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
