/*
 File: backend/src/Nabz.Application/Integrations/HisValueMapDomains.cs
 Description: کلیدهای DomainKey جدول مپینگ مقدار خام HIS → کد نبض
 Parent Dependencies: HisExternalValueMap
 */

namespace Nabz.Application.Integrations;

/// <summary>همهٔ مفاهیم انتخابی HIS از این کلیدها در HisExternalValueMap نگه داشته می‌شوند.</summary>
public static class HisValueMapDomains
{
    public const string Gender = "gender";
    public const string MaritalStatus = "marital_status";
    public const string JobCategory = "job_category";
    public const string Department = "department";
}

/// <summary>کاتالوگ رده شغلی نبض — هم‌تراز UI قرارداد.</summary>
public static class NabzJobCategories
{
    public static readonly string[] Canonical =
    [
        "عملیات و فنی",
        "مدیریت",
        "اداری و مالی",
        "فناوری و مهندسی",
        "خدمات و پشتیبانی",
    ];
}
