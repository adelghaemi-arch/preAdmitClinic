/*
 File: backend/src/Nabz.Application/Interfaces/IContractService.cs
 Description: قرارداد سازمانی، ایجاد/ویرایش پایه، اعضا، SMS، onboarding (UC-ADM / UC-SUP)
 Parent Dependencies: Domain enums
 */

using Nabz.Application.Common;
using Nabz.Domain.Enums;

namespace Nabz.Application.Interfaces;

public record ContractPathwayRuleDto(
    Guid Id, Guid? LibraryPathwayId,
    string Title, string Gender, int? MinAge, int? MaxAge, string JobCategory, string PathwayCode, int Priority);

public record ContractDto(
    Guid Id, string Code, string Title, string OrganizationName, string Status,
    string? SupervisorPhone, string? SupervisorName, int MemberCount,
    string? DefaultPathwayCode,
    IReadOnlyList<ContractPathwayRuleDto> PathwayRules,
    string? PartnerLogoStorageKey = null,
    string? HisInsuranceExternalId = null,
    string? HisInsuranceCode = null,
    string? HisInsuranceTitle = null);

public record ContractPartnerLogoUploadResult(string PartnerLogoStorageKey, string FileName, string ContentType, long SizeBytes);

public record ContractMemberDto(
    Guid Id, Guid ContractId,
    string FirstName, string LastName, string FullName,
    string NationalId, string Phone,
    DateOnly? BirthDate, int? Age, string? Gender, string? MaritalStatus,
    string? Department, string? JobCategory, string? PersonnelCode,
    string OnboardingStage, string? AssignedPathwayCode, string? AssignedPathwayTitle,
    string? MatchedPathwayTitle,
    bool ManualPathwayOverride,
    Guid? LinkedPatientId, string InviteToken,
    // شمارش دعوت برای badge قیف پس از SMS فردی/گروهی
    int SmsInviteCount, DateTime? LastSmsAt,
    // پیشرفت پرسشنامه پیش‌پذیرش (همگام با FormResponse)
    int ProfileProgressPct, string? AbandonedAtStep, DateTime? ProfileCompletedAt,
    /// <summary>None | Draft | Submitted</summary>
    string FormStatus, bool IntakeCompleted,
    string? FatherName = null,
    DateOnly? ScheduledVisitDate = null,
    string AppointmentStatus = "unscheduled");

public record PathwayRuleInput(
    string Title, string Gender, int? MinAge, int? MaxAge, string JobCategory, string PathwayCode, int Priority, Guid? LibraryPathwayId);

public record CreateContractRequest(
    string Title, string OrganizationName, string? Code, string? DefaultPathwayCode = null,
    /// <summary>مسیر A — پیوند اختیاری با شناسهٔ دیتابیس بیمه HIS.</summary>
    string? HisInsuranceExternalId = null);
/// <summary>ویرایش مشخصات پایه؛ Code پس از ایجاد قفل است.</summary>
public record UpdateContractRequest(
    string Title, string OrganizationName, string? DefaultPathwayCode = null,
    /// <summary>اگر null نباشد پیوند را ست/عوض می‌کند؛ رشته خالی = قطع پیوند.</summary>
    string? HisInsuranceExternalId = null);
public record UpdateSupervisorRequest(string FirstName, string LastName, string Phone, string? Title, string? NationalId, bool CanSendReminders);
public record ImportMemberRequest(
    string FirstName, string LastName, string NationalId, string Phone, DateOnly? BirthDate,
    string Gender, string? MaritalStatus, string? Department, string? JobCategory, string? PersonnelCode,
    /// <summary>نام پدر — اختیاری.</summary>
    string? FatherName = null,
    /// <summary>تاریخ مراجعه برنامه‌ای — اختیاری.</summary>
    DateOnly? ScheduledVisitDate = null,
    /// <summary>اگر کد مسیر معتبر قرارداد/کاتالوگ باشد مسیر override می‌شود؛ برچسب آزاد نادیده.</summary>
    string? PathwayCodeOrGroup = null,
    /// <summary>منبع رستر: excel | manual — پیش‌فرض manual.</summary>
    string? Source = null);

public record ImportMemberRowResult(string FirstName, string LastName, string NationalId, string Status, string? Reason);
public record ImportMembersResult(int Imported, int Duplicates, int Rejected, IReadOnlyList<ImportMemberRowResult> Results);

public record UpdateOnboardingRequest(OnboardingStage Stage, int? ProgressPct, string? AbandonedAtStep);

/// <summary>نتیجه بازمحاسبه قوانین: قبل از پذیرش خودکار؛ بعد از پذیرش دستی.</summary>
public record PathwayRulesReapplyResult(int Recalculated, int NeedsManual);

public record PathwayRecheckRowDto(
    Guid MemberId,
    string FullName,
    string? CurrentPathwayCode,
    string? CurrentPathwayTitle,
    string? CurrentMatchedTitle,
    string? ProposedPathwayCode,
    string? ProposedPathwayTitle,
    string? ProposedMatchedTitle,
    bool WouldChange,
    bool ManualOverride,
    bool Admitted,
    bool CanApply);

public record PathwayRecheckPreviewDto(IReadOnlyList<PathwayRecheckRowDto> Rows);
public record PathwayRecheckApplyRequest(IReadOnlyList<Guid> MemberIds);
public record PathwayRecheckApplyResult(int Applied, int Skipped);

public interface IContractService
{
    Task<ContractDto> CreateAsync(Guid clinicId, CreateContractRequest request, CancellationToken ct = default);
    Task<ContractDto> UpdateAsync(Guid contractId, UpdateContractRequest request, CancellationToken ct = default);
    /// <summary>UC-ADM-24 — فعال ↔ Inactive؛ فعال‌سازی از Inactive/Draft؛ غیرفعال فقط از Active.</summary>
    Task<ContractDto> SetStatusAsync(Guid contractId, bool isActive, CancellationToken ct = default);
    Task UpdateSupervisorAsync(Guid contractId, UpdateSupervisorRequest request, CancellationToken ct = default);
    Task UpdateApiAsync(Guid contractId, string? apiEndpoint, string? apiKey, CancellationToken ct = default);
    Task<ImportMembersResult> ImportMembersAsync(Guid contractId, IReadOnlyList<ImportMemberRequest> members, CancellationToken ct = default);
    Task<ContractMemberDto> UpdateMemberAsync(Guid memberId, ImportMemberRequest request, CancellationToken ct = default);
    Task DeleteMemberAsync(Guid memberId, CancellationToken ct = default);
    Task UpdateMemberOnboardingAsync(Guid memberId, UpdateOnboardingRequest request, CancellationToken ct = default);
    Task OverrideMemberPathwayAsync(Guid memberId, string pathwayCode, string pathwayTitle, CancellationToken ct = default);
    /// <summary>asSupervisor از claim سرور می‌آید نه از body کلاینت. templateId قالب پلتفرم؛ campaignTitle اختیاری برای لاگ.</summary>
    Task<int> SendBulkSmsAsync(Guid contractId, Guid templateId, string? campaignTitle, IReadOnlyList<Guid>? memberIds, Guid actingUserId, bool asSupervisor, CancellationToken ct = default);
    /// <param name="reapplyMembers">اگر false فقط اولویت/قوانین ذخیره می‌شود؛ جابه‌جایی اعضا با recheck.</param>
    Task<PathwayRulesReapplyResult> SavePathwayRulesAsync(Guid contractId, IReadOnlyList<PathwayRuleInput> rules, bool reapplyMembers = true, CancellationToken ct = default);
    Task<PathwayRulesReapplyResult> AttachLibraryPathwaysAsync(Guid contractId, IReadOnlyList<Guid> libraryPathwayIds, CancellationToken ct = default);
    Task<PathwayRulesReapplyResult> DetachPathwayRuleAsync(Guid contractId, Guid ruleId, CancellationToken ct = default);
    Task<PathwayRecheckPreviewDto> PreviewPathwayRecheckAsync(Guid contractId, CancellationToken ct = default);
    Task<PathwayRecheckApplyResult> ApplyPathwayRecheckAsync(Guid contractId, IReadOnlyList<Guid> memberIds, CancellationToken ct = default);
    Task<ContractDto?> GetAsync(Guid contractId, CancellationToken ct = default);
    Task<IReadOnlyList<ContractMemberDto>> ListMembersAsync(Guid contractId, CancellationToken ct = default);
    Task<PagedResultDto<ContractMemberDto>> ListMembersPagedAsync(
        Guid contractId, int page, int pageSize, string? q, CancellationToken ct = default);
    Task<IReadOnlyList<ContractDto>> ListByClinicAsync(Guid clinicId, CancellationToken ct = default);
    Task<ContractMemberDto?> GetMemberByInviteTokenAsync(string inviteToken, CancellationToken ct = default);
    Task<ContractMemberDto?> FindActiveMemberByNationalIdAsync(Guid clinicId, string nationalId, CancellationToken ct = default);
    Task<ContractFunnelStatsDto> GetFunnelStatsAsync(Guid contractId, CancellationToken ct = default);
    /// <summary>UC-ADM-26 — فقط پاسخ Submitted؛ عضو باید به بیمار لینک شده باشد.</summary>
    Task<MemberSubmittedFormDto?> GetMemberSubmittedFormAsync(Guid contractId, Guid memberId, CancellationToken ct = default);
    /// <summary>UC-ADM-22 — آپلود لوگوی سازمان/بانک طرف‌قرارداد.</summary>
    Task<ContractPartnerLogoUploadResult> UploadPartnerLogoAsync(
        Guid contractId, Stream content, string fileName, string contentType, CancellationToken ct = default);
    /// <summary>UC-ADM-34 — اتصال بعدی با ExternalId بیمه HIS؛ null یا خالی = قطع پیوند.</summary>
    Task<ContractDto> LinkHisInsuranceAsync(Guid contractId, string? hisInsuranceExternalId, CancellationToken ct = default);
    /// <summary>UC-ADM-33 — همگام بیماران HIS فقط به staging؛ بدون پیوند خطا.</summary>
    Task<HisPatientSyncResult> SyncMembersFromHisInsuranceAsync(Guid contractId, CancellationToken ct = default);
    /// <summary>فهرست staging بیماران بیمهٔ پیوندخوردهٔ قرارداد.</summary>
    Task<IReadOnlyList<HisPatientStagingDto>> ListHisPatientsAsync(Guid contractId, CancellationToken ct = default);
    /// <summary>UC-ADM-35 موج ۲ — چهار سطل reconciliation فایل‌اول در برابر staging HIS.</summary>
    Task<HisReconciliationDto> GetHisReconciliationAsync(Guid contractId, CancellationToken ct = default);
    /// <summary>UC-ADM-35 — فقط Enrich عضو موجود رستر از staging؛ ساخت عضو جدید از HIS ممنوع.</summary>
    Task<HisPatientApplyResult> ApplyHisPatientsAsync(
        Guid contractId, IReadOnlyList<Guid> stagingIds, CancellationToken ct = default);
}

public record HisPatientStagingDto(
    Guid Id,
    string ExternalId,
    string FirstName,
    string LastName,
    string? NationalId,
    string? PhoneRaw,
    string? GenderRaw,
    string? GenderNabz,
    DateOnly? BirthDate,
    string? FatherName,
    string? MaritalStatus,
    string? MaritalStatusNabz,
    string? Department,
    string? DepartmentNabz,
    string? JobCategory,
    string? JobCategoryNabz,
    string? PersonnelCode,
    bool IsActive,
    string MatchStatus,
    Guid? MatchedPersonId,
    Guid? MatchedContractMemberId,
    string? DiscrepancyJson,
    DateTime? LastSyncedAt,
    DateTime? AppliedAt,
    /// <summary>دادهٔ merged کامل است (نمایشی)؛ Enrich فقط برای MatchedMember</summary>
    bool IsApplyReady,
    /// <summary>فیلدهای ناقص برای غنی‌سازی / فعالیت</summary>
    IReadOnlyList<string> MissingFields);

/// <summary>سطر Matched در پنل reconciliation.</summary>
public record HisReconMatchedRow(
    Guid StagingId,
    Guid MemberId,
    string NationalId,
    string FirstName,
    string LastName,
    string? DiscrepancyJson,
    bool DataComplete,
    IReadOnlyList<string> MissingFields);

/// <summary>سطر فقط-HIS یا کدملی نامعتبر.</summary>
public record HisReconStagingRow(
    Guid StagingId,
    string? NationalId,
    string FirstName,
    string LastName,
    string? PhoneRaw,
    string? GenderNabz,
    string MatchStatus,
    bool DataComplete,
    IReadOnlyList<string> MissingFields);

/// <summary>عضو رستر که در staging بیمه دیده نشد.</summary>
public record HisReconRosterOnlyRow(
    Guid MemberId,
    string NationalId,
    string FirstName,
    string LastName);

public record HisReconciliationDto(
    int MatchedCount,
    int HisOnlyCount,
    int RosterOnlyCount,
    int InvalidCount,
    IReadOnlyList<HisReconMatchedRow> Matched,
    IReadOnlyList<HisReconStagingRow> HisOnly,
    IReadOnlyList<HisReconRosterOnlyRow> RosterOnly,
    IReadOnlyList<HisReconStagingRow> Invalid);

public record HisPatientSyncResult(
    int Upserted,
    int Matched,
    int Unmatched,
    int Inactive,
    int Skipped,
    IReadOnlyList<HisPatientStagingDto> Rows);

public record HisPatientApplyRowResult(
    Guid StagingId,
    string NationalId,
    string Status,
    string? Reason,
    Guid? MemberId);

public record HisPatientApplyResult(
    int Applied,
    int Rejected,
    IReadOnlyList<HisPatientApplyRowResult> Results);

public record ContractFunnelStatsDto(
    Guid ContractId, int MemberCount,
    int NotSent, int SmsSent, int LinkOpened, int LoggedIn, int Abandoned, int Completed, int LinkedPatients,
    /// <summary>اعضایی که پرسشنامه را شروع کرده‌اند (Draft / Abandoned با پیشرفت).</summary>
    int FormDraft,
    /// <summary>اعضایی که پیش‌پذیرش را تکمیل کرده‌اند.</summary>
    int FormSubmitted,
    /// <summary>موج ۷ — SMS ارسال‌شده بدون پیشرفت >۴۸س.</summary>
    int SmsDelayedCount = 0,
    /// <summary>موج ۷ — مرحلهٔ گیرکرده (رها/لینک باز قدیمی).</summary>
    int StaleStageCount = 0);

/// <summary>UC-ADM-26 — پاسخ submitted پرسشنامه برای خروجی PDF از قیف.</summary>
public record MemberSubmittedFormDto(
    Guid MemberId,
    Guid ContractId,
    Guid PatientId,
    Guid FormId,
    string FormCode,
    string FormTitle,
    DateTime? SubmittedAt,
    string FullName,
    string NationalId,
    int? Age,
    string? Gender,
    string OrganizationName,
    IReadOnlyList<FormAnswerInput> Answers);
