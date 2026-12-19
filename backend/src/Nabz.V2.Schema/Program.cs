/*
 File: backend/src/Nabz.V2.Schema/Program.cs
 Description: Offline DDL generator and explicit fresh-only initialization
 Parent Dependencies: Nabz.Database.EF.Sql, Microsoft.Data.SqlClient
*/
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Nabz.Database.EF.Sql.V2;
using System.Data;
using System.Text.RegularExpressions;

if (args.Length > 0 && args[0] == "--bootstrap-initial-identities")
    return await BootstrapCli.RunAsync(args);

var options = new DbContextOptionsBuilder<V2DbContext>()
    .UseSqlServer("Server=offline;Database=OnlyForSqlGeneration;Integrated Security=true;Encrypt=true;")
    .Options;
using var db = new V2DbContext(options);
var ddl = db.Database.GenerateCreateScript();
if (args.Length == 0 || args.SequenceEqual(["--print"]))
{
    // Omit all arguments for offline generation; this path never opens a connection.
    Console.Write(ddl);
    return 0;
}
if (args.Length != 3 || args[0] != "--initialize-empty" || args[1] != "--confirm-database" || string.IsNullOrWhiteSpace(args[2]))
{
    Console.Error.WriteLine("Usage: Nabz.V2.Schema [--print | --initialize-empty --confirm-database <exact_database_name> | --bootstrap-initial-identities --confirm-database <exact_database_name>]");
    return 2;
}

var connectionString = Environment.GetEnvironmentVariable("PREADMIT_V2_INITIALIZATION_CONNECTION");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Explicit PREADMIT_V2_INITIALIZATION_CONNECTION is required. No connection attempted.");
    return 2;
}
try
{
    var cs = new SqlConnectionStringBuilder(connectionString);
    var forbidden = new[] { "master", "model", "msdb", "tempdb", "NabzClinic" };
    if (string.IsNullOrWhiteSpace(cs.InitialCatalog) || forbidden.Contains(cs.InitialCatalog, StringComparer.OrdinalIgnoreCase)
        || !string.Equals(cs.InitialCatalog, args[2], StringComparison.Ordinal))
    {
        Console.Error.WriteLine("Database confirmation must exactly match a named non-system, non-legacy database. No connection attempted.");
        return 2;
    }
    await using var connection = new SqlConnection(cs.ConnectionString);
    await connection.OpenAsync();
    await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);
    async Task<object?> Scalar(string sql)
    {
        await using var command = new SqlCommand(sql, connection, transaction);
        return await command.ExecuteScalarAsync();
    }
    // Prevent simultaneous provisioning by cooperating initialization tools.
    var lockResult = await Scalar("DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'PreAdmitV2:Initialize', @LockMode=N'Exclusive', @LockOwner=N'Transaction', @LockTimeout=0; SELECT @r;");
    if (Convert.ToInt32(lockResult) < 0) throw new InvalidOperationException("initialization_lock_unavailable");
    var actual = (string?)await Scalar("SELECT DB_NAME();");
    if (!string.Equals(actual, args[2], StringComparison.Ordinal))
        throw new InvalidOperationException("database_confirmation_mismatch");
    // Metadata visibility must cover all objects, otherwise an empty check is unreliable.
    if (Convert.ToInt32(await Scalar("SELECT HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION');")) != 1)
        throw new InvalidOperationException("database_metadata_visibility_required");
    var userObjects = Convert.ToInt64(await Scalar("SELECT COUNT_BIG(*) FROM sys.objects WHERE is_ms_shipped = 0;"));
    var existingSchema = Convert.ToInt32(await Scalar("SELECT CASE WHEN SCHEMA_ID(N'v2') IS NULL THEN 0 ELSE 1 END;"));
    if (userObjects != 0 || existingSchema != 0)
    {
        await transaction.RollbackAsync();
        Console.Error.WriteLine("Refused: target database is not empty. No schema or data changes made.");
        return 3;
    }
    foreach (var batch in Regex.Split(ddl, @"(?im)^\s*GO\s*$").Where(x => !string.IsNullOrWhiteSpace(x)))
    {
        await using var command = new SqlCommand(batch, connection, transaction) { CommandTimeout = 120 };
        await command.ExecuteNonQueryAsync();
    }
    await transaction.CommitAsync();
    Console.WriteLine("Initial V2 schema created in the explicitly confirmed empty database. No seed data or migrations executed.");
    return 0;
}
catch (Exception ex)
{
    // Do not emit connection strings, SQL payloads, or provider exception messages.
    Console.Error.WriteLine($"Initialization failed; no commit confirmed. Exception type: {ex.GetType().Name}.");
    return 1;
}
