/*
 File: backend/src/Nabz.Infrastructure/Integrations/SqlHisInsuranceSource.cs
 Description: خواندن فقط‌خواندنی ویوهای usp_nafas_insurances / patients — بدون نوشتن روی Tdp؛ فیلتر ReceptionDate شمسی
 Parent Dependencies: IHisInsuranceSource, HisViewRowMapper, HisIntegrationOptions, ShamsiCalendarDate
 */

using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nabz.Application.Identity;
using Nabz.Application.Interfaces;
using Nabz.Application.Options;
using Nabz.Domain.Entities;

namespace Nabz.Infrastructure.Integrations;

public sealed class SqlHisInsuranceSource(
    IOptions<HisIntegrationOptions> options,
    IConfigurationHisConnection connection,
    ILogger<SqlHisInsuranceSource> logger) : IHisInsuranceSource
{
    public async Task<IReadOnlyList<HisInsuranceSourceRow>> FetchInsurancesAsync(
        Guid clinicId, DateTime? sinceUtc, CancellationToken ct = default)
    {
        var cs = connection.GetConnectionString();
        if (string.IsNullOrWhiteSpace(cs))
            throw new InvalidOperationException("رشتهٔ اتصال HIS تنظیم نشده است.");

        const string sql = """
            SELECT InsuranceCode, InsuranceName, ISDisabled
            FROM dbo.usp_nafas_insurances
            """;

        var rows = new List<HisInsuranceSourceRow>();
        try
        {
            await using var conn = new SqlConnection(cs);
            await conn.OpenAsync(ct);
            await using var cmd = new SqlCommand(sql, conn)
            {
                CommandType = CommandType.Text,
                CommandTimeout = Math.Clamp(options.Value.CommandTimeoutSeconds, 30, 600)
            };
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var mapped = HisViewRowMapper.MapInsurance(
                    reader.IsDBNull(0) ? null : reader.GetString(0),
                    reader.IsDBNull(1) ? null : reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetBoolean(2));
                if (mapped is not null) rows.Add(mapped);
            }
        }
        catch (SqlException ex) when (ex.Number == -2 || ex.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning(ex, "timeout خواندن کاتالوگ بیمه HIS");
            throw new InvalidOperationException(
                "مهلت خواندن کاتالوگ بیمه از بیمارستان تمام شد. بیمهٔ کوچک‌تر را امتحان کنید یا بعداً دوباره بزنید.", ex);
        }

        return rows;
    }

    public async Task<IReadOnlyList<HisInsurancePatientRow>> FetchPatientsByInsuranceAsync(
        Guid clinicId, string insuranceExternalId, DateTime? sinceUtc, CancellationToken ct = default)
    {
        var cs = connection.GetConnectionString();
        if (string.IsNullOrWhiteSpace(cs))
            throw new InvalidOperationException("رشتهٔ اتصال HIS تنظیم نشده است.");

        var insurance = (insuranceExternalId ?? "").Trim();
        if (insurance.Length == 0) return [];

        // فقط SELECT؛ بدون نوشتن روی Tdp
        const string sql = """
            SELECT ReceptionId, Insurancecode, ISCancel, FirstName, LastName, NationalNo,
                   MobileNumber, Sex, BirthDate, BirthDateMiladi, FatherName
            FROM dbo.usp_nafas_patients_by_insurance
            WHERE Insurancecode = @InsuranceCode
            """;

        var raw = new List<HisReceptionRawRow>();
        try
        {
            await using var conn = new SqlConnection(cs);
            await conn.OpenAsync(ct);
            await using var cmd = new SqlCommand(sql, conn)
            {
                CommandType = CommandType.Text,
                CommandTimeout = Math.Clamp(options.Value.CommandTimeoutSeconds, 30, 600)
            };
            cmd.Parameters.Add(new SqlParameter("@InsuranceCode", SqlDbType.NVarChar, 32) { Value = insurance });
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var receptionId = reader.IsDBNull(0) ? 0m : Convert.ToDecimal(reader.GetValue(0));
                var insCode = reader.IsDBNull(1) ? insurance : reader.GetString(1);
                var isCancel = !reader.IsDBNull(2) && reader.GetBoolean(2);
                var first = reader.IsDBNull(3) ? "" : reader.GetString(3);
                var last = reader.IsDBNull(4) ? "" : reader.GetString(4);
                var nid = reader.IsDBNull(5) ? null : reader.GetString(5);
                var mobile = reader.IsDBNull(6) ? null : reader.GetString(6);
                bool? sex = reader.IsDBNull(7) ? null : reader.GetBoolean(7);
                var birthJalali = reader.IsDBNull(8) ? null : reader.GetString(8);
                DateTime? birthMiladi = reader.IsDBNull(9) ? null : reader.GetDateTime(9);
                var father = reader.IsDBNull(10) ? null : reader.GetString(10);

                raw.Add(new HisReceptionRawRow(
                    receptionId, insCode, isCancel, first, last, nid, mobile, sex,
                    birthJalali, birthMiladi, father, ReceptionDateJalali: null));
            }
        }
        catch (SqlException ex) when (ex.Number == -2 || ex.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning(ex, "timeout خواندن بیماران HIS برای بیمه {Insurance}", insurance);
            throw new InvalidOperationException(
                "مهلت خواندن بیماران از بیمارستان تمام شد. برای بیمه‌های پرترافیک بعداً یا با بازهٔ محدودتر تلاش کنید.", ex);
        }

        return HisViewRowMapper.DedupePatientsByNationalId(insurance, raw);
    }

    public async Task<IReadOnlyList<HisReceptionSourceRow>> FetchReceptionsByInsuranceAsync(
        Guid clinicId,
        string insuranceExternalId,
        DateOnly? receptionFrom,
        DateOnly? receptionTo,
        CancellationToken ct = default)
    {
        var cs = connection.GetConnectionString();
        if (string.IsNullOrWhiteSpace(cs))
            throw new InvalidOperationException("رشتهٔ اتصال HIS تنظیم نشده است.");

        var insurance = (insuranceExternalId ?? "").Trim();
        if (insurance.Length == 0) return [];

        // undeduped؛ ReceptionDate در ویو nvarchar شمسی yyyy/MM/dd — مقایسهٔ لغوی با پارامتر جلالی
        const string sql = """
            SELECT ReceptionId, Insurancecode, ISCancel, FirstName, LastName, NationalNo,
                   MobileNumber, Sex, BirthDate, BirthDateMiladi, FatherName, ReceptionDate
            FROM dbo.usp_nafas_patients_by_insurance
            WHERE Insurancecode = @InsuranceCode
              AND (@From IS NULL OR ReceptionDate IS NULL OR ReceptionDate = N'' OR ReceptionDate >= @From)
              AND (@To IS NULL OR ReceptionDate IS NULL OR ReceptionDate = N'' OR ReceptionDate <= @To)
            """;

        var raw = new List<HisReceptionRawRow>();
        try
        {
            await using var conn = new SqlConnection(cs);
            await conn.OpenAsync(ct);
            await using var cmd = new SqlCommand(sql, conn)
            {
                CommandType = CommandType.Text,
                CommandTimeout = Math.Clamp(options.Value.CommandTimeoutSeconds, 30, 600)
            };
            cmd.Parameters.Add(new SqlParameter("@InsuranceCode", SqlDbType.NVarChar, 32) { Value = insurance });
            // تبدیل میلادی API → رشتهٔ شمسی صفرپر برای فیلتر روی nvarchar ویو
            cmd.Parameters.Add(new SqlParameter("@From", SqlDbType.NVarChar, 16)
            {
                Value = receptionFrom is null ? DBNull.Value : ShamsiCalendarDate.ToJalaliYmd(receptionFrom.Value)
            });
            cmd.Parameters.Add(new SqlParameter("@To", SqlDbType.NVarChar, 16)
            {
                Value = receptionTo is null ? DBNull.Value : ShamsiCalendarDate.ToJalaliYmd(receptionTo.Value)
            });
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var receptionId = reader.IsDBNull(0) ? 0m : Convert.ToDecimal(reader.GetValue(0));
                var insCode = reader.IsDBNull(1) ? insurance : reader.GetString(1);
                var isCancel = !reader.IsDBNull(2) && reader.GetBoolean(2);
                var first = reader.IsDBNull(3) ? "" : reader.GetString(3);
                var last = reader.IsDBNull(4) ? "" : reader.GetString(4);
                var nid = reader.IsDBNull(5) ? null : reader.GetString(5);
                var mobile = reader.IsDBNull(6) ? null : reader.GetString(6);
                bool? sex = reader.IsDBNull(7) ? null : reader.GetBoolean(7);
                var birthJalali = reader.IsDBNull(8) ? null : reader.GetString(8);
                DateTime? birthMiladi = reader.IsDBNull(9) ? null : reader.GetDateTime(9);
                var father = reader.IsDBNull(10) ? null : reader.GetString(10);
                string? receptionDateJalali = null;
                if (!reader.IsDBNull(11))
                {
                    var v = reader.GetValue(11);
                    receptionDateJalali = v switch
                    {
                        string s => s,
                        DateTime dt => ShamsiCalendarDate.ToJalaliYmd(DateOnly.FromDateTime(dt)),
                        _ => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture)
                    };
                }

                raw.Add(new HisReceptionRawRow(
                    receptionId, insCode, isCancel, first, last, nid, mobile, sex,
                    birthJalali, birthMiladi, father, receptionDateJalali));
            }
        }
        catch (SqlException ex) when (ex.Number == -2 || ex.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning(ex, "timeout خواندن مراجعات HIS برای بیمه {Insurance}", insurance);
            throw new InvalidOperationException(
                "مهلت خواندن مراجعات از بیمارستان تمام شد. بازهٔ تاریخ را کوتاه‌تر کنید.", ex);
        }

        return HisViewRowMapper.MapReceptions(raw);
    }

    public async Task<IReadOnlyList<HisCatalogSourceRow>> FetchCatalogAsync(Guid clinicId, CancellationToken ct = default)
    {
        var cs = connection.GetConnectionString();
        if (string.IsNullOrWhiteSpace(cs))
            throw new InvalidOperationException("رشتهٔ اتصال HIS تنظیم نشده است.");

        var list = new List<HisCatalogSourceRow>();
        try
        {
            await using var conn = new SqlConnection(cs);
            await conn.OpenAsync(ct);
            var timeout = Math.Clamp(options.Value.CommandTimeoutSeconds, 30, 600);

            // هر ویو جدا؛ خطای ستون/ویو یک گونه بقیه را نخواباند
            await TryAppendCatalogAsync(conn, timeout, ct, list, HisCatalogKinds.DoctorSpecialty, """
                SELECT CAST(BeneficiarySpecialId AS nvarchar(64)), NULL, BeneficiarySpecialName, CAST(1 AS bit)
                FROM dbo.usp_nafas_doctor_Specialties
                """);
            await TryAppendCatalogAsync(conn, timeout, ct, list, HisCatalogKinds.Doctor, """
                SELECT CAST(beneficiarycode AS nvarchar(64)),
                       NULLIF(LTRIM(RTRIM(CAST(PostNo AS nvarchar(64)))), N''),
                       COALESCE(NULLIF(LTRIM(RTRIM(BeneficiaryName)), N''),
                         LTRIM(RTRIM(ISNULL(FirstName,N'') + N' ' + ISNULL(LastName,N'')))),
                       CAST(CASE WHEN ISDisabled = 1 THEN 0 ELSE 1 END AS bit),
                       CAST(BeneficiarySpecialId AS nvarchar(64)), NULL
                FROM dbo.usp_nafas_doctors
                """, hasParent: true);
            await TryAppendCatalogAsync(conn, timeout, ct, list, HisCatalogKinds.ParaclinicChild, """
                SELECT CAST(paraclinicchildid AS nvarchar(64)), NULL, paraclinicchildname, CAST(1 AS bit)
                FROM dbo.usp_nafas_ParaclinicChild
                """);
            await TryAppendCatalogAsync(conn, timeout, ct, list, HisCatalogKinds.ServiceGroup, """
                SELECT CAST(SectionID AS nvarchar(64)), NULL, SectionName, CAST(1 AS bit)
                FROM dbo.usp_nafas_service_groups
                """);
            await TryAppendCatalogAsync(conn, timeout, ct, list, HisCatalogKinds.Service, """
                SELECT CAST(ServiceID AS nvarchar(64)),
                       NULLIF(LTRIM(RTRIM(ServiceCode)), N''),
                       ServiceName,
                       CAST(CASE WHEN ISDisabled = 1 THEN 0 ELSE 1 END AS bit),
                       CAST(SectionID AS nvarchar(64)),
                       CAST(ParaclinicChildID AS nvarchar(64))
                FROM dbo.usp_nafas_services
                """, hasParent: true, hasSecondary: true);
            await TryAppendCatalogAsync(conn, timeout, ct, list, HisCatalogKinds.DrugGroup, """
                SELECT CAST(MainGroupID AS nvarchar(64)), NULL, MainGroupEnglishName, CAST(1 AS bit)
                FROM dbo.usp_nafas_drug_groups
                """);
            await TryAppendCatalogAsync(conn, timeout, ct, list, HisCatalogKinds.Drug, """
                SELECT CAST(DrugDefinitionId AS nvarchar(64)),
                       NULLIF(LTRIM(RTRIM(DrugDefinitionCode)), N''),
                       COALESCE(
                         NULLIF(LTRIM(RTRIM(CAST(DrugDefinitionPersianName AS nvarchar(400)))), N''),
                         NULLIF(LTRIM(RTRIM(CAST(DrugDefinitionEnglishName AS nvarchar(400)))), N''),
                         CAST(DrugDefinitionId AS nvarchar(64))),
                       CAST(CASE WHEN IsDisableDrug = 1 THEN 0 ELSE 1 END AS bit),
                       CAST(MainGroupId AS nvarchar(64)), NULL
                FROM dbo.usp_nafas_drugs
                """, hasParent: true);
        }
        catch (SqlException ex) when (ex.Number == -2 || ex.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning(ex, "timeout خواندن کاتالوگ HIS");
            throw new InvalidOperationException("مهلت خواندن کاتالوگ بیمارستان تمام شد.", ex);
        }

        return list;
    }

    private async Task TryAppendCatalogAsync(
        SqlConnection conn,
        int timeout,
        CancellationToken ct,
        List<HisCatalogSourceRow> list,
        string kind,
        string sql,
        bool hasParent = false,
        bool hasSecondary = false)
    {
        try
        {
            await AppendCatalogAsync(conn, timeout, ct, list, kind, sql, hasParent, hasSecondary);
        }
        catch (SqlException ex)
        {
            logger.LogWarning(ex, "خواندن کاتالوگ HIS برای {Kind} ناموفق بود؛ گونه رد شد", kind);
        }
    }

    public Task<(IReadOnlyList<HisReceptionResultSourceRow> Rows, string? Warning)> FetchReceptionResultsAsync(
        Guid clinicId, string externalReceptionId, CancellationToken ct = default)
    {
        // ویو usp_nafas_orders_performed هنوز در Tdp تحویل نشده — خالی امن
        logger.LogInformation(
            "نتایج HIS برای ReceptionId={ReceptionId}: ویو orders_performed غایب است",
            externalReceptionId);
        IReadOnlyList<HisReceptionResultSourceRow> empty = [];
        return Task.FromResult<(IReadOnlyList<HisReceptionResultSourceRow> Rows, string? Warning)>(
            (empty, "ویوی نتیجهٔ انجام‌شده (orders_performed) هنوز از بیمارستان تحویل نشده است."));
    }

    private static async Task AppendCatalogAsync(
        SqlConnection conn,
        int timeout,
        CancellationToken ct,
        List<HisCatalogSourceRow> list,
        string kind,
        string sql,
        bool hasParent = false,
        bool hasSecondary = false)
    {
        await using var cmd = new SqlCommand(sql, conn)
        {
            CommandType = CommandType.Text,
            CommandTimeout = timeout
        };
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var externalId = reader.IsDBNull(0) ? "" : Convert.ToString(reader.GetValue(0))?.Trim() ?? "";
            if (externalId.Length == 0) continue;
            var code = reader.IsDBNull(1) ? null : reader.GetString(1);
            var title = reader.IsDBNull(2) ? externalId : reader.GetString(2);
            var active = !reader.IsDBNull(3) && reader.GetBoolean(3);
            string? parent = null;
            string? secondary = null;
            if (hasParent && reader.FieldCount > 4 && !reader.IsDBNull(4))
                parent = Convert.ToString(reader.GetValue(4))?.Trim();
            if (hasSecondary && reader.FieldCount > 5 && !reader.IsDBNull(5))
                secondary = Convert.ToString(reader.GetValue(5))?.Trim();
            list.Add(new HisCatalogSourceRow(kind, externalId, code, title?.Trim() ?? externalId, active, parent, secondary));
        }
    }
}

/// <summary>حل ConnectionString از Options یا ConnectionStrings:HisHospital.</summary>
public interface IConfigurationHisConnection
{
    string? GetConnectionString();
}

public sealed class ConfigurationHisConnection(
    IOptions<HisIntegrationOptions> options,
    IConfiguration configuration) : IConfigurationHisConnection
{
    public string? GetConnectionString()
    {
        var fromOpts = options.Value.ConnectionString?.Trim();
        if (!string.IsNullOrWhiteSpace(fromOpts)) return fromOpts;
        var fromCs = configuration.GetConnectionString("HisHospital")?.Trim();
        return string.IsNullOrWhiteSpace(fromCs) ? null : fromCs;
    }
}
