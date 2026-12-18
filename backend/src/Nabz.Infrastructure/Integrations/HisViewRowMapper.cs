/*
 File: backend/src/Nabz.Infrastructure/Integrations/HisViewRowMapper.cs
 Description: مپینگ خالص ستون ویوهای usp_nafas_* به DTO منبع — بدون ADO؛ ReceptionDate شمسی nvarchar
 Parent Dependencies: IHisInsuranceSource, IranNationalId, PersianTextNormalizer, ShamsiCalendarDate
 */

using Nabz.Application.Identity;
using Nabz.Application.Interfaces;

namespace Nabz.Infrastructure.Integrations;

/// <summary>ردیف خام پذیرش از ویوی patients_by_insurance قبل از dedupe.</summary>
public sealed record HisReceptionRawRow(
    decimal ReceptionId,
    string InsuranceCode,
    bool IsCancel,
    string FirstName,
    string LastName,
    string? NationalNo,
    string? MobileNumber,
    bool? Sex,
    string? BirthDateJalali,
    DateTime? BirthDateMiladi,
    string? FatherName,
    // ویو زنده: ReceptionDate = nvarchar شمسی yyyy/MM/dd — نه datetime
    string? ReceptionDateJalali);

public static class HisViewRowMapper
{
    public static HisInsuranceSourceRow? MapInsurance(
        string? insuranceCode, string? insuranceName, bool? isDisabled)
    {
        var code = DigitNormalizer.ToAsciiDigits((insuranceCode ?? "").Trim());
        if (code.Length == 0) return null;
        var title = PersianTextNormalizer.NormalizePersianLetters(
            string.IsNullOrWhiteSpace(insuranceName) ? code : insuranceName.Trim());
        return new HisInsuranceSourceRow(
            code,
            code,
            title.Length == 0 ? code : title,
            IsActive: isDisabled != true,
            IsDeleted: false);
    }

    /// <summary>
    /// از ردیف‌های پذیرش هم‌بیمه، per کدملی معتبر یک ردیف می‌سازد؛
    /// ExternalId = InsuranceCode:NationalId تا با یکتایی staging برخورد نکند.
    /// </summary>
    public static IReadOnlyList<HisInsurancePatientRow> DedupePatientsByNationalId(
        string insuranceExternalId,
        IEnumerable<HisReceptionRawRow> rows)
    {
        var insurance = DigitNormalizer.ToAsciiDigits(insuranceExternalId.Trim());
        var best = new Dictionary<string, HisReceptionRawRow>(StringComparer.Ordinal);

        foreach (var row in rows)
        {
            if (row.IsCancel) continue;
            var nid = IranNationalId.Normalize(row.NationalNo);
            if (!IranNationalId.IsValid(nid)) continue;

            if (!best.TryGetValue(nid, out var prev) || row.ReceptionId > prev.ReceptionId)
                best[nid] = row;
        }

        var list = new List<HisInsurancePatientRow>(best.Count);
        foreach (var (nid, row) in best)
        {
            DateOnly? gregorian = null;
            if (row.BirthDateMiladi is { } dt)
                gregorian = DateOnly.FromDateTime(dt);

            var genderRaw = row.Sex is null ? null : (row.Sex.Value ? "1" : "0");
            var phone = string.IsNullOrWhiteSpace(row.MobileNumber) ? null : row.MobileNumber.Trim();
            var jalali = string.IsNullOrWhiteSpace(row.BirthDateJalali)
                ? null
                : DigitNormalizer.ToAsciiDigits(row.BirthDateJalali.Trim());

            list.Add(new HisInsurancePatientRow(
                ExternalId: $"{insurance}:{nid}",
                NationalId: nid,
                FirstName: PersianTextNormalizer.NormalizePersianLetters(row.FirstName).Trim(),
                LastName: PersianTextNormalizer.NormalizePersianLetters(row.LastName).Trim(),
                Phone: phone,
                BirthDateGregorian: gregorian,
                BirthDateJalali: jalali,
                GenderRaw: genderRaw,
                FatherName: string.IsNullOrWhiteSpace(row.FatherName)
                    ? null
                    : PersianTextNormalizer.NormalizePersianLetters(row.FatherName).Trim(),
                PersonnelCode: null,
                MaritalStatus: null,
                Department: null,
                JobCategory: null,
                IsActive: true,
                IsDeleted: false));
        }

        return list;
    }

    /// <summary>مپ undeduped برای UC-ADM-36 — هر ReceptionId یک ردیف.</summary>
    public static IReadOnlyList<HisReceptionSourceRow> MapReceptions(IEnumerable<HisReceptionRawRow> rows)
    {
        var list = new List<HisReceptionSourceRow>();
        foreach (var row in rows)
        {
            var nid = IranNationalId.Normalize(row.NationalNo);
            var genderRaw = row.Sex is null ? null : (row.Sex.Value ? "1" : "0");
            var phone = string.IsNullOrWhiteSpace(row.MobileNumber) ? null : row.MobileNumber.Trim();
            // پارس شمسی بدون قید تولد؛ نامعتبر → null (ردیج حفظ می‌شود)
            DateOnly? receptionDate = ShamsiCalendarDate.TryParseCalendarDate(row.ReceptionDateJalali, out var g)
                ? g
                : null;
            list.Add(new HisReceptionSourceRow(
                ExternalReceptionId: DigitNormalizer.ToAsciiDigits(row.ReceptionId.ToString("0")),
                NationalId: nid,
                FirstName: PersianTextNormalizer.NormalizePersianLetters(row.FirstName).Trim(),
                LastName: PersianTextNormalizer.NormalizePersianLetters(row.LastName).Trim(),
                Phone: phone,
                GenderRaw: genderRaw,
                ReceptionDate: receptionDate,
                IsCancelled: row.IsCancel));
        }
        return list;
    }

    /// <summary>ردیف خام انجام‌شده — وقتی ویو orders_performed برسد؛ تا آن زمان SQL خالی‌امن است.</summary>
    public sealed record HisReceptionResultRawRow(
        string ReceptionId,
        string LineId,
        string? ServiceExternalId,
        string? Title,
        string? DomainRaw,
        string? StatusRaw,
        string? ValueRaw);

    /// <summary>UC-ADM-39 — مپ خطوط نتیجه؛ LineId خالی رد می‌شود.</summary>
    public static IReadOnlyList<HisReceptionResultSourceRow> MapReceptionResults(
        IEnumerable<HisReceptionResultRawRow> rows)
    {
        var list = new List<HisReceptionResultSourceRow>();
        foreach (var row in rows)
        {
            var rid = DigitNormalizer.ToAsciiDigits((row.ReceptionId ?? "").Trim());
            var line = DigitNormalizer.ToAsciiDigits((row.LineId ?? "").Trim());
            if (rid.Length == 0 || line.Length == 0) continue;
            var title = PersianTextNormalizer.NormalizePersianLetters(row.Title ?? "").Trim();
            if (title.Length == 0) title = line;
            list.Add(new HisReceptionResultSourceRow(
                rid,
                line,
                string.IsNullOrWhiteSpace(row.ServiceExternalId) ? null : DigitNormalizer.ToAsciiDigits(row.ServiceExternalId.Trim()),
                title,
                string.IsNullOrWhiteSpace(row.DomainRaw) ? null : row.DomainRaw.Trim(),
                string.IsNullOrWhiteSpace(row.StatusRaw) ? null : row.StatusRaw.Trim(),
                string.IsNullOrWhiteSpace(row.ValueRaw) ? null : row.ValueRaw.Trim()));
        }
        return list;
    }
}
