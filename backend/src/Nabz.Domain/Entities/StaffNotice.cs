/*
 File: backend/src/Nabz.Domain/Entities/StaffNotice.cs
 Description: اعلان داخلی برای ادمین کلینیک / ادمین کل (مثلاً خلاصه پیش‌پذیرش غایب)
 Parent Dependencies: EntityBase
 */

using Nabz.Domain.Common;

namespace Nabz.Domain.Entities;

public class StaffNotice : EntityBase
{
    public Guid? ClinicId { get; set; }
    public Clinic? Clinic { get; set; }
    public Guid? PatientId { get; set; }
    public Patient? Patient { get; set; }
    /// <summary>مثلاً PreadmitSummaryMissing</summary>
    public string Kind { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    /// <summary>نقش‌های مخاطب با کاما: Admin,Platform</summary>
    public string AudienceRoles { get; set; } = "Admin,Platform";
    public bool Acknowledged { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public Guid? AcknowledgedByUserId { get; set; }
}

public static class StaffNoticeKinds
{
    public const string PreadmitSummaryMissing = "PreadmitSummaryMissing";
}
