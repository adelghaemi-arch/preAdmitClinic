/*
 File: backend/src/Nabz.V2.Schema/BootstrapCli.cs
 Description: Interactive operator-only installation bootstrap, never invoked on API startup
 Parent Dependencies: Nabz.Application, Nabz.Infrastructure, Nabz.Database.EF.Sql
*/
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Nabz.Application.V2;
using Nabz.Database.EF.Sql.V2;
using Nabz.Infrastructure.V2;

internal static class BootstrapCli
{
    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length != 3 || args[1] != "--confirm-database" ||
            Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            Console.Error.WriteLine("Use an interactive, private terminal: --bootstrap-initial-identities --confirm-database <exact_database_name>");
            return 2;
        }
        try
        {
            var raw = Environment.GetEnvironmentVariable("PREADMIT_V2_BOOTSTRAP_CONNECTION");
            if (string.IsNullOrWhiteSpace(raw)) return Reject("Explicit PREADMIT_V2_BOOTSTRAP_CONNECTION is required.");
            var cs = new SqlConnectionStringBuilder(raw);
            var forbidden = new[] { "master", "model", "msdb", "tempdb", "NabzClinic" };
            if (string.IsNullOrWhiteSpace(cs.InitialCatalog) || forbidden.Contains(cs.InitialCatalog, StringComparer.OrdinalIgnoreCase) ||
                !string.Equals(cs.InitialCatalog, args[2], StringComparison.Ordinal))
                return Reject("Database confirmation must exactly match a named non-system, non-legacy database.");

            Console.WriteLine("Enter real, independently verified installation identities only. No ordinary patient data or default accounts.");
            Console.WriteLine("Keep this terminal private. Activation codes are shown once; deliver each separately to the verified person, not via a shared mobile.");
            var hospital = Read("Hospital name");
            var product = Person("Product administrator");
            var admin = Person("Hospital administrator");
            var physician = Person("Fallback physician");
            if (Read("Type VERIFIED to confirm identity and role verification") != "VERIFIED")
                return Reject("Confirmation not provided; no connection attempted.");

            // اتصال فقط پس از تأیید نام و هویت‌ها انجام می‌شود؛ دیتابیس مختلط قدیمی/جدید مجاز نیست.
            await using (var connection = new SqlConnection(cs.ConnectionString))
            {
                await connection.OpenAsync();
                const string verifySql = "SELECT CASE WHEN DB_NAME() = @name AND HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION') = 1 AND SCHEMA_ID(N'v2') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.objects WHERE is_ms_shipped = 0 AND schema_id <> SCHEMA_ID(N'v2')) THEN 1 ELSE 0 END;";
                await using var verify = new SqlCommand(verifySql, connection);
                verify.Parameters.AddWithValue("@name", args[2]);
                if (Convert.ToInt32(await verify.ExecuteScalarAsync()) != 1)
                {
                    Console.Error.WriteLine("Refused: target does not have a standalone visible V2 schema with the confirmed name. No changes made.");
                    return 3;
                }
            }
            var options = new DbContextOptionsBuilder<V2DbContext>().UseSqlServer(cs.ConnectionString).Options;
            await using var db = new V2DbContext(options);
            var repos = new V2Repositories(db);
            var service = new BootstrapService(new V2BootstrapRepository(db), repos, repos, TimeProvider.System);
            var result = await service.InitializeAsync(new(hospital, product, admin, physician), default);
            Console.WriteLine("Installation identities committed. Secure individual handover required:");
            foreach (var invite in result.Invitations)
                Console.WriteLine($"{invite.Role} | {invite.AccountId} | expires {invite.ExpiresAt:O} | activation code: {invite.ActivationCode}");
            return 0;
        }
        catch (Exception ex)
        {
            // پیام خطای SQL یا مقادیر ورودی و رازها در خروجی خطا نمایش داده نمی‌شوند.
            Console.Error.WriteLine($"Bootstrap failed; no commit confirmed. Exception type: {ex.GetType().Name}.");
            return 1;
        }
    }

    private static int Reject(string message) { Console.Error.WriteLine(message + " No connection attempted."); return 2; }
    private static string Read(string label) { Console.Write(label + ": "); return Console.ReadLine()?.Trim() ?? ""; }
    private static VerifiedBootstrapPerson Person(string role)
    {
        Console.WriteLine(role);
        return new(Read("National ID (10 ASCII digits)"), Read("First name"), Read("Last name"),
            Read("Registered canonical mobile"), Read("Identity verification reference (non-PII)"));
    }
}
