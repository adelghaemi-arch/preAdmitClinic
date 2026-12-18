/*
 File: backend/src/Nabz.Application/Options/HisIntegrationOptions.cs
 Description: اتصال فقط‌خواندنی HIS + seed اختیاری وقتی ConnectionString خالی است
 Parent Dependencies: —
 */

namespace Nabz.Application.Options;

public sealed class HisIntegrationOptions
{
    public const string SectionName = "HisIntegration";

    /// <summary>
    /// اگر خالی باشد از ConnectionStrings:HisHospital خوانده می‌شود.
    /// غیرخالی → SqlHisInsuranceSource؛ خالی → seed.
    /// </summary>
    public string? ConnectionString { get; set; }

    public int CommandTimeoutSeconds { get; set; } = 120;

    /// <summary>سقف ردیف در یک sync مراجعات (UC-ADM-36)؛ پیش‌فرض ۵۰۰۰.</summary>
    public int MaxReceptionsPerSync { get; set; } = 5000;

    public List<HisInsuranceSeedRow> SeedInsurances { get; set; } = [];
    public List<HisPatientSeedRow> SeedPatients { get; set; } = [];
    public List<HisReceptionSeedRow> SeedReceptions { get; set; } = [];
    public List<HisCatalogSeedRow> SeedCatalog { get; set; } = [];
    public List<HisReceptionResultSeedRow> SeedReceptionResults { get; set; } = [];
}

public sealed class HisCatalogSeedRow
{
    public string? Kind { get; set; }
    public string? ExternalId { get; set; }
    public string? Code { get; set; }
    public string? Title { get; set; }
    public bool IsActive { get; set; } = true;
    public string? ParentExternalId { get; set; }
    public string? SecondaryExternalId { get; set; }
}

public sealed class HisReceptionResultSeedRow
{
    public string? ExternalReceptionId { get; set; }
    public string? ExternalLineId { get; set; }
    public string? ServiceExternalId { get; set; }
    public string? Title { get; set; }
    public string? DomainRaw { get; set; }
    public string? StatusRaw { get; set; }
    public string? ValueRaw { get; set; }
}

public sealed class HisReceptionSeedRow
{
    public string? InsuranceExternalId { get; set; }
    /// <summary>ReceptionId بیمارستان</summary>
    public string? ReceptionId { get; set; }
    public string? NationalId { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Phone { get; set; }
    public string? Gender { get; set; }
    public DateOnly? ReceptionDate { get; set; }
    public bool IsCancel { get; set; }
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
