/*
 File: backend/src/Nabz.Domain/Entities/ClinicalChartSummaryReadModel.cs
 Description: جدول فلت خلاصهٔ پاسخ بالینی برای GET سریع clinical-summaries
 Parent Dependencies: EntityBase
 */
using Nabz.Domain.Common;

namespace Nabz.Domain.Entities;

/// <summary>یک ردیف per FormResponse بالینی — SummaryJson = ClinicalChartSummaryDto.</summary>
public class ClinicalChartSummaryReadModel : EntityBase
{
    public Guid PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public Guid ClinicId { get; set; }
    public Guid VisitId { get; set; }
    public Guid ResponseId { get; set; }
    public Guid FormId { get; set; }
    public string FormCode { get; set; } = "";
    public string FormTitle { get; set; } = "";
    public Guid AuthorUserId { get; set; }
    public string Status { get; set; } = "";
    public DateTime? SubmittedAt { get; set; }
    public int FilledCount { get; set; }
    public int ItemCount { get; set; }
    public int SpecialCount { get; set; }
    public int RedFlagCount { get; set; }
    /// <summary>JSON سریال‌شدهٔ ClinicalChartSummaryDto (camelCase).</summary>
    public string SummaryJson { get; set; } = "{}";
    public int SchemaVersion { get; set; }
    public DateTime BuiltAt { get; set; } = DateTime.UtcNow;
    /// <summary>هم‌تراز FormResponse.UpdatedAt هنگام build.</summary>
    public DateTime SourceUpdatedAt { get; set; }
}
