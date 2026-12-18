/*
 File: backend/src/Nabz.Domain/Entities/HisCatalogItem.cs
 Description: کاتالوگ فقط‌خواندنی HIS (پزشک/درجه/خدمت/دارو/…) — UC-ADM-38
 Parent Dependencies: EntityBase, Clinic
 */

using Nabz.Domain.Common;

namespace Nabz.Domain.Entities;

/// <summary>گونهٔ ردیف کاتالوگ — برچسب UI صادق با reality-map.</summary>
public static class HisCatalogKinds
{
    public const string DoctorSpecialty = "doctor_specialty"; // درجه/مقطع نه تخصص بالینی
    public const string Doctor = "doctor";
    public const string ParaclinicChild = "paraclinic_child";
    public const string ServiceGroup = "service_group"; // ≈ گروه آزمایش
    public const string Service = "service";
    public const string DrugGroup = "drug_group";
    public const string Drug = "drug";
}

/// <summary>یکتا per (ClinicId, Kind, ExternalId).</summary>
public class HisCatalogItem : EntityBase
{
    public Guid ClinicId { get; set; }
    public Clinic Clinic { get; set; } = null!;

    public string Kind { get; set; } = string.Empty;
    public string ExternalId { get; set; } = string.Empty;
    public string? Code { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    /// <summary>مثلاً SpecialtyId پزشک، SectionID خدمت، MainGroupId دارو</summary>
    public string? ParentExternalId { get; set; }

    /// <summary>فیلد کمکی دوم (مثلاً ParaclinicChildID خدمت)</summary>
    public string? SecondaryExternalId { get; set; }

    public DateTime? LastSyncedAt { get; set; }
    public string SourceSystem { get; set; } = "HIS";
}
