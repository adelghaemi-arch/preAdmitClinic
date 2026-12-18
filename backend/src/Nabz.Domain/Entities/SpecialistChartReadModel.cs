/*
 File: backend/src/Nabz.Domain/Entities/SpecialistChartReadModel.cs
 Description: جدول فلت خواندن سریع پرونده پزشک (shell JSON)
 Parent Dependencies: EntityBase
 */
using Nabz.Domain.Common;

namespace Nabz.Domain.Entities;

/// <summary>یک ردیف per بیمار — payload سبک chart برای GET سریع.</summary>
public class SpecialistChartReadModel : EntityBase
{
    public Guid PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public Guid ClinicId { get; set; }
    /// <summary>JSON سریال‌شدهٔ PatientChartDto (بدون clinicalSummaries سنگین).</summary>
    public string ChartJson { get; set; } = "{}";
    public DateTime BuiltAt { get; set; } = DateTime.UtcNow;
    /// <summary>نسخهٔ شکل shell؛ با bump ثابت در PatientService همهٔ ردیف‌های کهنه rebuild می‌شوند.</summary>
    public int SchemaVersion { get; set; }
}
