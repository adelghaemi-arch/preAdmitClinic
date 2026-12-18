/*
 File: backend/src/Nabz.Domain/Entities/PacsStudy.cs
 Description: اسکلت فقط‌خواندنی مطالعات تصویر PACS (موج ۷) — بدون ادغام صف
 Parent Dependencies: EntityBase, Clinic, Patient
 */

using Nabz.Domain.Common;

namespace Nabz.Domain.Entities;

/// <summary>مطالعهٔ تصویر — منبع seed یا فید خالی‌امن تا ویو بیمارستان.</summary>
public class PacsStudy : EntityBase
{
    public Guid ClinicId { get; set; }
    public Clinic Clinic { get; set; } = null!;

    public Guid? PatientId { get; set; }
    public Patient? Patient { get; set; }

    public string ExternalStudyId { get; set; } = string.Empty;
    public string Modality { get; set; } = "OT";
    public string TitleFa { get; set; } = string.Empty;
    public DateOnly? StudyDate { get; set; }
    public string Status { get; set; } = "available";
    public string SourceSystem { get; set; } = "PACS";
    public DateTime? LastSyncedAt { get; set; }
}
