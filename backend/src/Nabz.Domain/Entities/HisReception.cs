/*
 File: backend/src/Nabz.Domain/Entities/HisReception.cs
 Description: تاریخچهٔ پذیرش HIS — دانه ReceptionId؛ جدا از HisPatientStaging و ClinicalVisit
 Parent Dependencies: EntityBase, Clinic, Person
 */

using Nabz.Domain.Common;

namespace Nabz.Domain.Entities;

/// <summary>آینهٔ یک مراجعهٔ بیمارستان؛ یکتا per (ClinicId, HisInsuranceExternalId, ExternalReceptionId).</summary>
public class HisReception : EntityBase
{
    public Guid ClinicId { get; set; }
    public Clinic Clinic { get; set; } = null!;

    /// <summary>شناسهٔ بیمهٔ HIS که فید با آن فیلتر شده</summary>
    public string HisInsuranceExternalId { get; set; } = string.Empty;

    /// <summary>ReceptionId بیمارستان به‌صورت رشته</summary>
    public string ExternalReceptionId { get; set; } = string.Empty;

    /// <summary>کدملی کانونیکال پس از نرمال؛ ممکن است نامعتبر/خالی باشد</summary>
    public string? NationalId { get; set; }

    public DateOnly? ReceptionDate { get; set; }
    public bool IsCancelled { get; set; }

    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? PhoneRaw { get; set; }
    public string? GenderRaw { get; set; }

    /// <summary>پس از تطبیق NID با Person (اختیاری؛ Enrich نمی‌کند)</summary>
    public Guid? PersonId { get; set; }
    public Person? Person { get; set; }

    public DateTime? LastSyncedAt { get; set; }
}
