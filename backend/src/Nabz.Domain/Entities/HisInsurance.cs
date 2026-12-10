/*
 File: backend/src/Nabz.Domain/Entities/HisInsurance.cs
 Description: کاتالوگ بیمه همگام‌شده از HIS — کلید ExternalId؛ Code اختیاری؛ وضعیت فعال همگام می‌شود
 Parent Dependencies: EntityBase, Clinic
 */

using Nabz.Domain.Common;

namespace Nabz.Domain.Entities;

/// <summary>
/// بیمهٔ سازمانی HIS. یکتا per (ClinicId, ExternalId).
/// Code ممکن است خالی/غیریکتا باشد؛ ملاک پیوند همیشه ExternalId است.
/// </summary>
public class HisInsurance : EntityBase
{
    public Guid ClinicId { get; set; }
    public Clinic Clinic { get; set; } = null!;
    /// <summary>شناسهٔ ردیف در دیتابیس HIS — کلید پایدار الزامی</summary>
    public string ExternalId { get; set; } = string.Empty;
    /// <summary>کد نمایشی در صورت وجود؛ الزامی و یکتا نیست</summary>
    public string? Code { get; set; }
    public string Title { get; set; } = string.Empty;
    /// <summary>وضعیت جاری در HIS؛ با هر sync به‌روز می‌شود (امروز فعال، فردا غیرفعال)</summary>
    public bool IsActive { get; set; } = true;
    public DateTime? LastSyncedAt { get; set; }
    public string SourceSystem { get; set; } = "HIS";
}
