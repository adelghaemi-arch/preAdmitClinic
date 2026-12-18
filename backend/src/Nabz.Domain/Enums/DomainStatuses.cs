/*
 File: backend/src/Nabz.Domain/Enums/DomainStatuses.cs
 Description: وضعیت‌های دامنهٔ v1 (فرم، onboarding، ضدتقلب، کلینیک)
 Parent Dependencies: none
 */

namespace Nabz.Domain.Enums;

public enum FormPublishStatus
{
    Draft = 0,
    Published = 1,
    Archived = 2
}

public enum FormResponseStatus
{
    Draft = 0,
    Submitted = 1
}

/// <summary>جداسازی پیش‌پذیرش از فرم بالینی — بدون فیلتر Kind، intake می‌شکند.</summary>
public enum FormKind
{
    PreAdmit = 0,
    Clinical = 1
}

/// <summary>فرم کلینیک یا اختصاصی پزشک.</summary>
public enum FormOwnerScope
{
    Clinic = 0,
    Specialist = 1
}

/// <summary>کانال resolve فرم — runtime محصول فقط Active؛ Preview برای Admin/Platform.</summary>
public enum FormChannel
{
    Active = 0,
    Preview = 1
}

/// <summary>
/// قیف پیش‌ثبت‌نام قرارداد — مستقل از نوبت‌دهی (خارج v1).
/// </summary>
public enum OnboardingStage
{
    NotSent = 0,
    SmsSent = 1,
    LinkOpened = 2,
    LoggedIn = 3,
    Abandoned = 4,
    Completed = 5
}

/// <summary>وضعیت تطبیق ردیف staging بیمار HIS با Person/ContractMember بر اساس کدملی.</summary>
public enum HisPatientMatchStatus
{
    Unmatched = 0,
    MatchedPerson = 1,
    MatchedMember = 2,
    NationalIdInvalid = 3
}

public enum FraudReviewStatus
{
    Pending = 0,
    Cleared = 1,
    Flagged = 2
}

public enum ClinicStatus
{
    Onboarding = 0,
    Active = 1,
    Suspended = 2
}

/// <summary>سامانه پیامک فعال کلینیک — None یعنی ارسال واقعی غیرفعال (مگر FixedOtp).</summary>
public enum ClinicSmsProvider
{
    None = 0,
    Kavenegar = 1,
    /// <summary>سامانه پیامک طوبی (TSMS — sms.tsms.ir)</summary>
    Touba = 2
}

public enum UserPhotoKind
{
    Portrait = 0,
    FraudAuto = 1,
    FraudConfirm = 2
}

public enum EvidencePackageKind
{
    CameraSession = 0,
    Burst = 1,
    Day = 2
}

public enum ContractStatus
{
    Draft = 0,
    Active = 1,
    Completed = 2,
    // غیرفعال دستی ادمین — جدا از Draft/Completed
    Inactive = 3
}

/// <summary>وضعیت قالب گزارش EMR — جدا از FormPublishStatus تا دامنه مخلوط نشود.</summary>
public enum ReportTemplateStatus
{
    Draft = 0,
    Published = 1
}
