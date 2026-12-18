/*
 File: backend/src/Nabz.Domain/Entities/HisPatientStaging.cs
 Description: Staging بیماران HIS — قبل از اعمال به Person/ContractMember
 Parent Dependencies: EntityBase, Clinic, Person, ContractMember
 */

using Nabz.Domain.Common;
using Nabz.Domain.Enums;

namespace Nabz.Domain.Entities;

/// <summary>آینهٔ فید بیمار HIS؛ یکتا per (ClinicId, ExternalId). Sync به رستر مستقیم نمی‌نویسد.</summary>
public class HisPatientStaging : EntityBase
{
    public Guid ClinicId { get; set; }
    public Clinic Clinic { get; set; } = null!;
    /// <summary>کلید PersonMatch: معمولاً {InsuranceExternalId}:{NationalId} — نه ReceptionId.</summary>
    public string ExternalId { get; set; } = string.Empty;
    /// <summary>شناسهٔ دیتابیس بیمهٔ HIS که فید با آن فیلتر شده</summary>
    public string HisInsuranceExternalId { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? NationalId { get; set; }
    public string? PhoneRaw { get; set; }
    public string? GenderRaw { get; set; }
    public string? BirthDateJalali { get; set; }
    public DateOnly? BirthDateGregorianRaw { get; set; }
    public string? FatherName { get; set; }
    /// <summary>تاهل خام HIS</summary>
    public string? MaritalStatus { get; set; }
    /// <summary>واحد سازمانی خام HIS</summary>
    public string? Department { get; set; }
    /// <summary>رده شغلی خام HIS</summary>
    public string? JobCategory { get; set; }
    public string? PersonnelCode { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>میلادی resolve‌شده (ترجیح میلادی HIS، وگرنه پارس شمسی)</summary>
    public DateOnly? BirthDate { get; set; }
    /// <summary>کدهای نبض پس از HisExternalValueMap — خالی = هنوز مپ نشده</summary>
    public string? GenderNabz { get; set; }
    public string? MaritalStatusNabz { get; set; }
    public string? JobCategoryNabz { get; set; }
    public string? DepartmentNabz { get; set; }

    public HisPatientMatchStatus MatchStatus { get; set; } = HisPatientMatchStatus.Unmatched;
    public Guid? MatchedPersonId { get; set; }
    public Person? MatchedPerson { get; set; }
    public Guid? MatchedContractMemberId { get; set; }
    public ContractMember? MatchedContractMember { get; set; }
    /// <summary>JSON سادهٔ مغایرت فیلدی HIS در برابر Person (در صورت match)</summary>
    public string? DiscrepancyJson { get; set; }

    public DateTime? LastSyncedAt { get; set; }
    public DateTime? AppliedAt { get; set; }
}
