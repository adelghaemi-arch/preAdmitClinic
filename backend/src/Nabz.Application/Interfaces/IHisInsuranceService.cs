/*
 File: backend/src/Nabz.Application/Interfaces/IHisInsuranceService.cs
 Description: همگام و فهرست کاتالوگ بیمه HIS — کلید ExternalId + وضعیت فعال (UC-ADM-32)
 Parent Dependencies: —
 */

namespace Nabz.Application.Interfaces;

public record HisInsuranceDto(
    Guid Id,
    string ExternalId,
    string? Code,
    string Title,
    bool IsActive,
    DateTime? LastSyncedAt);

public record HisInsuranceSyncResult(int Upserted, int Deactivated);

/// <summary>ردیف خام از منبع HIS؛ ExternalId الزامی است.</summary>
public record HisInsuranceSourceRow(
    string ExternalId,
    string? Code,
    string Title,
    bool IsActive,
    bool IsDeleted);

/// <summary>ردیف بیمار تحت یک بیمه؛ فیلتر با ExternalId بیمه.</summary>
public record HisInsurancePatientRow(
    /// <summary>شناسهٔ دیتابیس بیمار HIS — کلید staging</summary>
    string ExternalId,
    string NationalId,
    string FirstName,
    string LastName,
    string? Phone,
    /// <summary>تاریخ تولد میلادی در صورت وجود</summary>
    DateOnly? BirthDateGregorian,
    /// <summary>تاریخ تولد شمسی خام در صورت وجود (مثلاً 1355/02/15)</summary>
    string? BirthDateJalali,
    /// <summary>جنسیت خام HIS — از جدول مپینگ به کد نبض تبدیل می‌شود؛ اختیاری</summary>
    string? GenderRaw,
    string? FatherName,
    string? PersonnelCode,
    string? MaritalStatus,
    string? Department,
    string? JobCategory,
    bool IsActive,
    bool IsDeleted);

public interface IHisInsuranceSource
{
    Task<IReadOnlyList<HisInsuranceSourceRow>> FetchInsurancesAsync(Guid clinicId, DateTime? sinceUtc, CancellationToken ct = default);
    Task<IReadOnlyList<HisInsurancePatientRow>> FetchPatientsByInsuranceAsync(
        Guid clinicId, string insuranceExternalId, DateTime? sinceUtc, CancellationToken ct = default);
}

public interface IHisInsuranceService
{
    Task<IReadOnlyList<HisInsuranceDto>> ListAsync(Guid clinicId, bool activeOnly = true, CancellationToken ct = default);
    Task<HisInsuranceSyncResult> SyncAsync(Guid clinicId, CancellationToken ct = default);
}
