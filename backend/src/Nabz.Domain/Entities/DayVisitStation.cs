/*
 File: backend/src/Nabz.Domain/Entities/DayVisitStation.cs
 Description: ایستگاه روزمراجعه (صف بریده‌شده) — UC-ADM-42 / OWN-15 / SPC-24
 Parent Dependencies: EntityBase, Patient, Clinic
 */

using Nabz.Domain.Common;

namespace Nabz.Domain.Entities;

/// <summary>وضعیت ایستگاه روز — بدون reorder چنداتاقه.</summary>
public static class DayVisitStationStatuses
{
    public const string Pending = "pending";
    public const string Waiting = "waiting";
    public const string CheckedIn = "checked_in";
    public const string InProgress = "in_progress";
    public const string Completed = "completed";
}

/// <summary>وضعیت نوبت عضو قرارداد — UC-ADM-41.</summary>
public static class ContractAppointmentStatuses
{
    public const string Unscheduled = "unscheduled";
    public const string Pinned = "pinned";
    public const string AutoScheduled = "auto_scheduled";
    public const string CheckedIn = "checked_in";
    public const string VisitDone = "visit_done";
}

/// <summary>یکتایی نرم: (PatientId, VisitDate, StepOrder).</summary>
public class DayVisitStation : EntityBase
{
    public Guid ClinicId { get; set; }
    public Clinic Clinic { get; set; } = null!;
    public Guid PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public DateOnly VisitDate { get; set; }
    public string RoomCode { get; set; } = string.Empty;
    public string TitleFa { get; set; } = string.Empty;
    public int StepOrder { get; set; }
    public string Status { get; set; } = DayVisitStationStatuses.Pending;
    public DateTime? CheckedInAt { get; set; }
    public DateTime? CalledAt { get; set; }
    public Guid? CalledByUserId { get; set; }
}
