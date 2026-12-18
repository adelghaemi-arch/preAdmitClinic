/*
 File: backend/src/Nabz.Application/Interfaces/IPatientService.cs
 Description: ثبت بیمار، تغییر موبایل ادمین، وضعیت پیش‌پذیرش، chart پزشک
 Parent Dependencies: none
 */

namespace Nabz.Application.Interfaces;

public record PatientDto(
    Guid Id, string FirstName, string LastName, string FullName,
    string NationalId, string Phone, DateOnly? BirthDate, int? Age, string? Gender, string? MaritalStatus,
    bool IntakeCompleted, string? AssignedPathwayTitle, Guid? OwnerUserId,
    string? Description = null,
    double? HomeLat = null,
    double? HomeLon = null,
    string? HomeAddress = null,
    string? HomePlaque = null,
    string? HomeUnit = null,
    string? HomePostalCode = null,
    bool JourneyIntroSeen = false,
    string? FatherName = null,
    /// <summary>از عضو قرارداد لینک‌شده؛ بنر پیش‌پذیرش.</summary>
    DateOnly? ScheduledVisitDate = null,
    /// <summary>کد QR پذیرش برای اتصال همراه (UC-OWN-17 / CMP-02).</summary>
    string? QrToken = null);

/// <summary>پلاک در مسیر CompanionHome اختیاری است؛ در فرم دموگرافیک از JSON اجباری می‌شود.</summary>
public record UpdatePatientHomeAddressRequest(
    double HomeLat,
    double HomeLon,
    string HomeAddress,
    string? HomePlaque = null,
    string? HomeUnit = null,
    string? HomePostalCode = null);

/// <summary>ایستگاه برنامه‌ریزی‌شدهٔ مسیر برای پنل سلامتجو (جدا از صف کلینیک).</summary>
public record PathwayItineraryStationDto(
    Guid StationDefId,
    string RoomCode,
    string TitleFa,
    int StepOrder,
    bool IsOptional,
    bool Confirmed,
    DateTime? ConfirmedAt);

public record OwnerIntakeSnapshotDto(
    PatientDto Patient,
    string? FormStatus,
    Guid? FormId,
    string? FormCode,
    int DocumentGroupCount,
    bool HasPortrait,
    int GpsPointCount,
    /// <summary>needs_form | already_complete</summary>
    string IntakeGate,
    string? IntakeGateMessage,
    /// <summary>introduced | not_introduced | mobile_mismatch</summary>
    string HospitalIntroStatus = "not_introduced",
    string? HospitalName = null,
    string? IntroducedMobileMasked = null,
    /// <summary>نام/نام‌خانوادگی/کدملی/تاریخ‌تولد حداقل.</summary>
    bool ProfileComplete = false,
    /// <summary>کلید فایل پرتره برای تامنیل بخش اطلاعات پایه (بدون data URL).</summary>
    string? PortraitStorageKey = null,
    IReadOnlyList<PathwayItineraryStationDto>? PathwayItinerary = null,
    /// <summary>درصد پیشرفت پیش‌نویس پرسشنامه (۰–۱۰۰)؛ برای نقشه راه قبل از intake کامل.</summary>
    int FormProgressPct = 0);

/// <summary>پاسخ پر تخصصی برای نگاه سریع — بدون دموگرافیک/متا؛ IsSpecial مثل اولویت بالینی پیش‌پذیرش.</summary>
public record ClinicalChartFilledAnswerDto(
    string ItemCode,
    string LabelFa,
    string? ValueCode,
    string? ValueRaw,
    string? Notes,
    bool IsRedFlag,
    bool HasNotes,
    bool IsSpecial);

public record ClinicalChartSectionDto(
    string SectionCode,
    string SectionTitle,
    IReadOnlyList<ClinicalChartFilledAnswerDto> Answers);

/// <summary>خلاصهٔ پاسخ بالینی روی chart — شمارش + بخش‌های پر برای مرور.</summary>
public record ClinicalChartSummaryDto(
    Guid ResponseId,
    Guid FormId,
    string FormTitle,
    string FormCode,
    Guid AuthorUserId,
    string Status,
    DateTime? SubmittedAt,
    int FilledCount,
    int ItemCount,
    IReadOnlyList<ClinicalChartSectionDto> FilledSections);

public record PatientChartDto(
    PatientDto Patient,
    string? FormStatus,
    Guid? FormId,
    string? FormCode,
    IReadOnlyList<DocumentGroupDto> Documents,
    string? PortraitStorageKey,
    IReadOnlyList<GpsPointDto> RecentGps,
    Guid? OpenClinicalVisitId = null,
    IReadOnlyList<ClinicalChartSummaryDto>? ClinicalSummaries = null);

/// <summary>وضعیت پیش‌پذیرش برای ادمین — بدون متن پاسخ پزشکی.</summary>
public record PatientIntakeStatusDto(
    PatientDto Patient,
    string? FormStatus,
    Guid? FormId,
    string? FormCode,
    int DocumentGroupCount,
    bool HasPortrait,
    int GpsPointCount,
    string? Description);

/// <summary>نتیجه استعلام پذیرش: بیمار کلینیک + عضویت قرارداد فعال.</summary>
public record AdmissionLookupDto(
    bool Ok,
    bool Found,
    bool InContract,
    bool Blocked,
    string? Error,
    PatientDto? Patient);

/// <summary>ویرایش پروفایل — بدون موبایل/کدملی؛ Gender فقط برای Admin.</summary>
public record UpdatePatientProfileRequest(
    string? FirstName = null,
    string? LastName = null,
    DateOnly? BirthDate = null,
    string? MaritalStatus = null,
    string? Gender = null,
    bool ClearBirthDate = false,
    double? HomeLat = null,
    double? HomeLon = null,
    string? HomeAddress = null,
    string? HomePlaque = null,
    string? HomeUnit = null,
    string? HomePostalCode = null,
    bool ApplyHome = false,
    string? FatherName = null);

public record PatientProfileRevisionDto(
    Guid Id,
    DateTime At,
    string Field,
    string? OldValue,
    string? NewValue,
    Guid ChangedByUserId,
    string Source);

public interface IPatientService
{
    /// <summary>پذیرش idempotent عضو قرارداد — مسیر ادمین و soft-admit ورود.</summary>
    Task<PatientDto> EnsureAdmittedFromMemberAsync(Guid memberId, CancellationToken ct = default);
    Task<PatientDto> AdmitContractMemberAsync(Guid memberId, CancellationToken ct = default);
    Task<PatientDto?> GetAsync(Guid patientId, CancellationToken ct = default);
    Task<PatientDto?> LookupByNationalIdAsync(Guid clinicId, string nationalId, CancellationToken ct = default);
    Task<AdmissionLookupDto> AdmissionLookupByNationalIdAsync(Guid clinicId, string nationalId, CancellationToken ct = default);
    Task<IReadOnlyList<PatientDto>> SearchAsync(Guid clinicId, string? query, int take = 50, CancellationToken ct = default);
    Task<PatientDto?> GetForOwnerAsync(Guid userId, CancellationToken ct = default);
    Task<OwnerIntakeSnapshotDto?> GetOwnerIntakeSnapshotAsync(Guid userId, CancellationToken ct = default);
    /// <summary>تأیید خوداظهاری حضور در ایستگاه مسیر — بدون الزام ترتیب؛ idempotent.</summary>
    Task<PathwayItineraryStationDto> ConfirmPathwayStationAsync(Guid ownerUserId, Guid stationDefId, CancellationToken ct = default);
    Task<PatientChartDto?> GetChartAsync(Guid patientId, CancellationToken ct = default);
    /// <summary>بازسازی بی‌صدأ shell فلت (Hangfire / catch-up).</summary>
    Task RebuildChartReadModelAsync(Guid patientId, CancellationToken ct = default);
    /// <summary>enqueue برای بیماران با miss/stale؛ برمی‌گرداند تعداد enqueue‌شده.</summary>
    Task<int> EnqueueStaleChartReadModelsAsync(int take = 50, CancellationToken ct = default);
    /// <summary>خلاصه فرم‌های visit باز — از جدول فلت؛ miss → sync rebuild.</summary>
    Task<IReadOnlyList<ClinicalChartSummaryDto>> GetClinicalChartSummariesAsync(
        Guid patientId, CancellationToken ct = default);
    /// <summary>بازسازی بی‌صدأ خلاصهٔ یک FormResponse بالینی.</summary>
    Task RebuildClinicalChartSummaryAsync(Guid responseId, CancellationToken ct = default);
    /// <summary>enqueue برای responseهای miss/stale؛ برمی‌گرداند تعداد enqueue‌شده.</summary>
    Task<int> EnqueueStaleClinicalChartSummariesAsync(int take = 50, CancellationToken ct = default);
    /// <summary>enqueue rebuild همهٔ responseهای یک FormId (بعد از Publish/ساختار).</summary>
    Task<int> EnqueueClinicalSummariesForFormAsync(Guid formId, CancellationToken ct = default);
    Task<PatientIntakeStatusDto?> GetIntakeStatusAsync(Guid patientId, CancellationToken ct = default);
    Task<PatientDto> UpdatePhoneAsync(Guid patientId, string phone, CancellationToken ct = default);
    Task<PatientDto> UpdateHomeAddressAsync(Guid patientId, Guid actingUserId, UpdatePatientHomeAddressRequest body, CancellationToken ct = default);
    Task<PatientDto> UpdateMyProfileAsync(Guid ownerUserId, UpdatePatientProfileRequest body, CancellationToken ct = default);
    Task<PatientDto> UpdateProfileAsync(Guid patientId, Guid actingUserId, UpdatePatientProfileRequest body, bool allowGender, CancellationToken ct = default);
    /// <summary>علامت دیدن مقدمهٔ مسیر — فقط مالک پرونده.</summary>
    Task<PatientDto> DismissJourneyIntroAsync(Guid ownerUserId, CancellationToken ct = default);
    Task<IReadOnlyList<PatientProfileRevisionDto>> ListProfileRevisionsAsync(Guid patientId, int take = 100, CancellationToken ct = default);
    Task SyncOpenDraftDemographicsAsync(Guid patientId, CancellationToken ct = default);
}
