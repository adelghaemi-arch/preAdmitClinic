/*
 File: backend/src/Nabz.Application/Options/HisIntegrationOptions.cs
 Description: تنظیمات موقت seed برای کاتالوگ بیمه/بیمار HIS تا اتصال View/SP
 Parent Dependencies: —
 */

namespace Nabz.Application.Options;

public sealed class HisIntegrationOptions
{
    public const string SectionName = "HisIntegration";

    public List<HisInsuranceSeedRow> SeedInsurances { get; set; } = [];
    public List<HisPatientSeedRow> SeedPatients { get; set; } = [];
}

public sealed class HisInsuranceSeedRow
{
    /// <summary>شناسهٔ دیتابیس HIS — الزامی</summary>
    public string? ExternalId { get; set; }
    public string? Code { get; set; }
    public string? Title { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
}

public sealed class HisPatientSeedRow
{
    public string? InsuranceExternalId { get; set; }
    /// <summary>شناسهٔ دیتابیس بیمار HIS</summary>
    public string? ExternalId { get; set; }
    public string? NationalId { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Phone { get; set; }
    /// <summary>مترادف قدیمی = BirthDateGregorian</summary>
    public DateOnly? BirthDate { get; set; }
    public DateOnly? BirthDateGregorian { get; set; }
    public string? BirthDateJalali { get; set; }
    /// <summary>جنسیت خام HIS</summary>
    public string? Gender { get; set; }
    public string? FatherName { get; set; }
    public string? PersonnelCode { get; set; }
    public string? MaritalStatus { get; set; }
    public string? Department { get; set; }
    public string? JobCategory { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
}
