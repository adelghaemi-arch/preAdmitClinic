/*
 File: backend/src/Nabz.Application/Interfaces/Repositories/IRepositories.cs
 Description: قراردادهای Repository دامنهٔ v1
 Parent Dependencies: Nabz.Domain
 */

using Nabz.Domain.Entities;
using Nabz.Domain.Enums;

namespace Nabz.Application.Interfaces.Repositories;

public interface IPersonRepository
{
    Task<Person?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Person?> GetByNationalIdAsync(string nationalId, CancellationToken ct = default);
    Task<List<Person>> ListByMobileAsync(string mobile, CancellationToken ct = default);
    Task AddAsync(Person person, CancellationToken ct = default);
}

public interface IUserRepository
{
    /// <summary>اولین کاربر با این موبایل Person — فقط وقتی یکتا بودن فرض شده؛ ترجیح ListByMobileAsync.</summary>
    Task<User?> GetByMobileAsync(string mobile, CancellationToken ct = default);
    Task<List<User>> ListByMobileAsync(string mobile, CancellationToken ct = default);
    Task<User?> GetByNationalIdAsync(string nationalId, CancellationToken ct = default);
    Task<User?> GetByPersonIdAsync(Guid personId, CancellationToken ct = default);
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(User user, CancellationToken ct = default);
    Task<List<UserRoleAssignment>> ListRolesAsync(Guid userId, CancellationToken ct = default);
    void AddRole(UserRoleAssignment assignment);
    /// <summary>فهرست کاربران؛ در صورت excludeHavingRole کاربران دارای آن نقش حذف می‌شوند. q روی نام/نام‌خانوادگی/موبایل/کدملی.</summary>
    Task<List<User>> ListUsersAsync(AppRole? excludeHavingRole = null, int take = 500, string? q = null, CancellationToken ct = default);
    Task<(List<User> Items, int TotalCount)> ListUsersPagedAsync(
        AppRole? excludeHavingRole, int skip, int take, string? q, CancellationToken ct = default);
}

public interface IAuthRepository
{
    Task AddOtpAsync(OtpChallenge challenge, CancellationToken ct = default);
    /// <summary>آخرین OTP مصرف‌نشده برای موبایل و Purpose مشخص.</summary>
    Task<OtpChallenge?> GetLatestActiveOtpAsync(string mobile, string purpose, CancellationToken ct = default);
    Task AddSessionAsync(AuthSession session, CancellationToken ct = default);
    Task<AuthSession?> GetSessionByIdAsync(Guid id, CancellationToken ct = default);
    Task<AuthSession?> GetActiveSessionByTokenHashAsync(string tokenHash, CancellationToken ct = default);
    Task<List<AuthSession>> ListActiveSessionsAsync(Guid userId, CancellationToken ct = default);
    Task AddMultiSessionAlertAsync(MultiSessionAlert alert, CancellationToken ct = default);
    Task<MultiSessionAlert?> GetMultiSessionAlertAsync(Guid id, CancellationToken ct = default);
    Task<List<MultiSessionAlert>> ListMultiSessionAlertsAsync(FraudReviewStatus? status, int take, CancellationToken ct = default);
}

public interface IClinicRepository
{
    Task<Clinic?> GetCurrentAsync(CancellationToken ct = default);
    Task<Clinic?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(Clinic clinic, CancellationToken ct = default);
}

public interface IClinicStationRepository
{
    Task<List<ClinicStation>> ListByClinicAsync(Guid clinicId, bool activeOnly, CancellationToken ct = default);
    Task<ClinicStation?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<ClinicStation?> GetByClinicAndCodeAsync(Guid clinicId, string code, CancellationToken ct = default);
    Task AddAsync(ClinicStation station, CancellationToken ct = default);
    /// <summary>همگام‌سازی عنوان ایستگاه‌های مسیر با کد اتاق.</summary>
    Task<int> SyncPathwayStationTitlesAsync(string roomCode, string titleFa, CancellationToken ct = default);
}

public interface IHisInsuranceRepository
{
    Task<List<HisInsurance>> ListByClinicAsync(Guid clinicId, bool activeOnly, CancellationToken ct = default);
    Task<HisInsurance?> GetByClinicAndExternalIdAsync(Guid clinicId, string externalId, CancellationToken ct = default);
    Task AddAsync(HisInsurance row, CancellationToken ct = default);
}

public interface IHisExternalValueMapRepository
{
    Task<HisExternalValueMap?> FindAsync(Guid clinicId, string domainKey, string externalValue, CancellationToken ct = default);
    Task AddAsync(HisExternalValueMap row, CancellationToken ct = default);
}

public interface IHisPatientStagingRepository
{
    Task<HisPatientStaging?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<HisPatientStaging?> GetByClinicAndExternalIdAsync(Guid clinicId, string externalId, CancellationToken ct = default);
    Task<List<HisPatientStaging>> ListByClinicAndInsuranceAsync(
        Guid clinicId, string hisInsuranceExternalId, CancellationToken ct = default);
    Task AddAsync(HisPatientStaging row, CancellationToken ct = default);
}

public interface IHisReceptionRepository
{
    Task<HisReception?> GetByClinicInsuranceReceptionAsync(
        Guid clinicId, string hisInsuranceExternalId, string externalReceptionId, CancellationToken ct = default);
    Task<List<HisReception>> ListByClinicAndInsuranceAsync(
        Guid clinicId,
        string hisInsuranceExternalId,
        DateOnly? from,
        DateOnly? to,
        bool includeCancelled,
        string? nationalId = null,
        CancellationToken ct = default);
    /// <summary>تاریخچهٔ مراجعات لینک‌شده به Person در کلینیک (UC-SPC-22 / UC-ADM-37).</summary>
    Task<List<HisReception>> ListByClinicPersonAsync(
        Guid clinicId,
        Guid personId,
        DateOnly? from,
        DateOnly? to,
        bool includeCancelled,
        CancellationToken ct = default);
    Task AddAsync(HisReception row, CancellationToken ct = default);
}

public interface IHisCatalogRepository
{
    Task<HisCatalogItem?> GetByClinicKindExternalAsync(
        Guid clinicId, string kind, string externalId, CancellationToken ct = default);
    Task<List<HisCatalogItem>> ListByClinicAsync(
        Guid clinicId, string? kind, bool activeOnly, CancellationToken ct = default);
    Task AddAsync(HisCatalogItem row, CancellationToken ct = default);
}

public interface IHisReceptionResultRepository
{
    Task<HisReceptionResult?> GetByClinicReceptionLineAsync(
        Guid clinicId, string externalReceptionId, string externalLineId, CancellationToken ct = default);
    Task<List<HisReceptionResult>> ListByClinicReceptionAsync(
        Guid clinicId, string externalReceptionId, CancellationToken ct = default);
    Task<List<HisReceptionResult>> ListByClinicReceptionIdsAsync(
        Guid clinicId, IReadOnlyList<string> externalReceptionIds, CancellationToken ct = default);
    Task AddAsync(HisReceptionResult row, CancellationToken ct = default);
}

/// <summary>موج ۷ — مطالعات PACS فقط‌خواندنی.</summary>
public interface IPacsStudyRepository
{
    Task<List<PacsStudy>> ListByPatientAsync(Guid patientId, CancellationToken ct = default);
    Task<List<PacsStudy>> ListByClinicAsync(Guid clinicId, int take = 100, CancellationToken ct = default);
    Task AddAsync(PacsStudy row, CancellationToken ct = default);
}

public interface IContractRepository
{
    Task<CorporateContract?> GetByIdAsync(Guid id, bool includeMembers = false, CancellationToken ct = default);
    Task<List<CorporateContract>> ListByClinicAsync(Guid clinicId, CancellationToken ct = default);
    /// <summary>قرارداد Active همان کلینیک که به این ExternalId بیمه وصل است (غیر از excludeContractId).</summary>
    Task<CorporateContract?> FindActiveByHisInsuranceExternalIdAsync(
        Guid clinicId, string hisInsuranceExternalId, Guid? excludeContractId = null, CancellationToken ct = default);
    Task<Dictionary<Guid, int>> CountMembersByContractIdsAsync(IReadOnlyList<Guid> contractIds, CancellationToken ct = default);
    Task<(List<ContractMember> Items, int TotalCount)> ListMembersPagedAsync(
        Guid contractId, int skip, int take, string? q, CancellationToken ct = default);
    Task AddAsync(CorporateContract contract, CancellationToken ct = default);
    Task<ContractMember?> GetMemberByIdAsync(Guid memberId, CancellationToken ct = default);
    /// <summary>عضو فعال قرارداد کلینیک با کد ملی (برای گیت پذیرش).</summary>
    Task<ContractMember?> FindActiveMemberByNationalIdAsync(Guid clinicId, string nationalId, CancellationToken ct = default);
    /// <summary>اعضای فعال قرارداد کلینیک با موبایل Person یا IntroducedMobile.</summary>
    Task<List<ContractMember>> ListActiveMembersByPhoneAsync(Guid clinicId, string mobile, CancellationToken ct = default);
    /// <summary>عضویت‌های ContractMember برای کدملی‌ها؛ پیش‌فرض فقط Active مگر includeInactive.</summary>
    Task<List<ContractMembershipLink>> ListMembershipSummariesByNationalIdsAsync(
        IReadOnlyList<string> nationalIds, Guid? clinicIdFilter, bool includeInactive = false, CancellationToken ct = default);
    /// <summary>عنوان قراردادها بر اساس Id؛ پیش‌فرض فقط Active مگر includeInactive.</summary>
    Task<List<ContractTitleLink>> ListContractTitlesByIdsAsync(
        IReadOnlyList<Guid> contractIds, Guid? clinicIdFilter, bool includeInactive = false, CancellationToken ct = default);
    Task<ContractMember?> GetMemberByInviteTokenAsync(string token, CancellationToken ct = default);
    Task AddMemberAsync(ContractMember member, CancellationToken ct = default);
    void RemoveMember(ContractMember member);
    Task AddSmsLogAsync(ContractSmsLog log, CancellationToken ct = default);
    Task<ContractSupervisor?> GetSupervisorByPhoneAsync(string phone, CancellationToken ct = default);
    void RemovePathwayRules(IEnumerable<ContractPathwayRule> rules);
    Task<ContractPathwayRule?> GetPathwayRuleByIdAsync(Guid ruleId, CancellationToken ct = default);
    /// <summary>قوانین قرارداد متصل به یک قانون کتابخانه (برای همگام‌سازی ویرایش).</summary>
    Task<List<ContractPathwayRule>> ListPathwayRulesByLibraryPathwayIdAsync(Guid libraryPathwayId, CancellationToken ct = default);
    Task AddPathwayRuleAsync(ContractPathwayRule rule, CancellationToken ct = default);
}

public interface IPathwayCatalogRepository
{
    Task<PathwayDefinition?> GetByIdAsync(Guid id, bool includeStations = true, CancellationToken ct = default);
    Task<PathwayDefinition?> GetByCodeAsync(string code, bool includeStations = true, CancellationToken ct = default);
    Task<PathwayStationDef?> GetStationByIdAsync(Guid stationDefId, CancellationToken ct = default);
    Task<List<PathwayDefinition>> ListActiveAsync(CancellationToken ct = default);
    Task<List<PathwayDefinition>> ListAsync(string? query, bool libraryOnly, int take, CancellationToken ct = default);
    Task<int> CountAsync(CancellationToken ct = default);
    Task AddAsync(PathwayDefinition def, CancellationToken ct = default);
    void Remove(PathwayDefinition def);
    void RemoveRange(IEnumerable<PathwayDefinition> defs);
    void RemoveStations(IEnumerable<PathwayStationDef> stations);
    Task<int> CountAttachedContractsAsync(Guid pathwayId, CancellationToken ct = default);
    /// <summary>آمار اعضا بر اساس عنوان مسیر متصل از کتابخانه.</summary>
    Task<(int ActiveMatched, int PreviouslyUsed)> CountMemberUsageAsync(Guid pathwayId, CancellationToken ct = default);
    Task<List<PatientPathwayStationProgress>> ListProgressByPatientAsync(Guid patientId, CancellationToken ct = default);
    Task<PatientPathwayStationProgress?> GetProgressAsync(Guid patientId, Guid stationDefId, CancellationToken ct = default);
    Task AddProgressAsync(PatientPathwayStationProgress progress, CancellationToken ct = default);
}

/// <summary>لینک عضویت برای enrichment لیست کاربران ادمین.</summary>
public record ContractMembershipLink(string NationalId, Guid ContractId, string Title, Guid ClinicId, string Status);

/// <summary>عنوان قرارداد برای نقش ناظر.</summary>
public record ContractTitleLink(Guid ContractId, string Title, Guid ClinicId, string Status);

public interface IPatientRepository
{
    Task<Patient?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Patient?> GetByNationalIdAsync(string nationalId, Guid clinicId, CancellationToken ct = default);
    Task<Patient?> GetByPersonIdAsync(Guid personId, Guid clinicId, CancellationToken ct = default);
    Task<Patient?> GetByOwnerUserIdAsync(Guid userId, CancellationToken ct = default);
    /// <summary>یافتن پرونده با QR پذیرش (کلینیک‌گسترده).</summary>
    Task<Patient?> GetByQrTokenAsync(string qrToken, CancellationToken ct = default);
    /// <summary>نقشه OwnerUserId → Patient برای لیست کاربران پلتفرم (بدون N+1).</summary>
    Task<Dictionary<Guid, Guid>> MapPatientIdsByOwnerUserIdsAsync(IReadOnlyList<Guid> userIds, CancellationToken ct = default);
    Task<Patient?> GetByPhoneAsync(string phone, Guid clinicId, CancellationToken ct = default);
    Task<List<Patient>> ListByPhoneAsync(string phone, Guid clinicId, CancellationToken ct = default);
    Task<List<Patient>> SearchAsync(Guid clinicId, string? query, int take, CancellationToken ct = default);
    Task AddAsync(Patient patient, CancellationToken ct = default);
    Task<SpecialistChartReadModel?> GetChartReadModelAsync(Guid patientId, CancellationToken ct = default);
    Task UpsertChartReadModelAsync(SpecialistChartReadModel row, CancellationToken ct = default);
    Task DeleteChartReadModelAsync(Guid patientId, CancellationToken ct = default);
    /// <summary>بیماران بدون ردیف فلت، SchemaVersion کهنه، یا BuiltAt قدیمی‌تر از Patient.UpdatedAt.</summary>
    Task<List<Guid>> ListPatientIdsNeedingChartRebuildAsync(int schemaVersion, int take, CancellationToken ct = default);
}

public interface IPatientProfileRevisionRepository
{
    Task AddRangeAsync(IEnumerable<PatientProfileRevision> items, CancellationToken ct = default);
    Task<List<PatientProfileRevision>> ListByPatientAsync(Guid patientId, int take, CancellationToken ct = default);
}

public interface IFormChannelPointerRepository
{
    Task<FormChannelPointer?> GetAsync(Guid clinicId, FormKind kind, string code, CancellationToken ct = default);
    Task<List<FormChannelPointer>> ListByClinicAsync(Guid clinicId, FormKind kind, CancellationToken ct = default);
    Task AddAsync(FormChannelPointer pointer, CancellationToken ct = default);
}

public interface IFormRepository
{
    Task<FormDefinition?> GetByIdAsync(Guid id, bool includeStructure = true, CancellationToken ct = default);
    /// <summary>resolve از FormChannelPointer؛ fallback برای seed اولیه.</summary>
    Task<FormDefinition?> ResolveByChannelAsync(Guid clinicId, FormKind kind, string code, FormChannel channel, bool includeStructure = true, CancellationToken ct = default);
    Task<List<FormDefinition>> ListChannelFormsAsync(Guid clinicId, FormKind kind, FormChannel channel, bool includeStructure = true, CancellationToken ct = default);
    Task<int> GetMaxVersionAsync(Guid clinicId, FormKind kind, string code, CancellationToken ct = default);
    Task<List<FormDefinition>> ListVersionsByCodeAsync(Guid clinicId, FormKind kind, string code, bool includeStructure = false, CancellationToken ct = default);
    /// <summary>پیش‌فرض فقط PreAdmit تا فرم بالینی وارد intake نشود.</summary>
    Task<List<FormDefinition>> ListByClinicAsync(Guid clinicId, FormKind kind = FormKind.PreAdmit, CancellationToken ct = default);
    Task<List<FormDefinition>> ListByClinicWithStructureAsync(Guid clinicId, FormKind kind = FormKind.PreAdmit, CancellationToken ct = default);
    Task AddAsync(FormDefinition form, CancellationToken ct = default);
    /// <summary>پاسخ پیش‌پذیرش (Author/Visit خالی). includeAnswers=false فقط وضعیت/FormId.</summary>
    Task<FormResponse?> GetResponseAsync(
        Guid patientId, Guid formId, CancellationToken ct = default, bool includeAnswers = true);
    /// <summary>آخرین Submitted پیش‌پذیرش بیمار؛ اختیاری محدود به FormCode (هر نسخه).</summary>
    Task<FormResponse?> GetLatestSubmittedPreadmitAsync(
        Guid patientId, string? formCode = null, CancellationToken ct = default, bool includeAnswers = true);
    Task AddResponseAsync(FormResponse response, CancellationToken ct = default);
    // درج صریح answer با state Added — جلوگیری از 409 روی ValueGenerated
    Task AddAnswerAsync(FormAnswer answer, CancellationToken ct = default);
    void RemoveAnswers(IEnumerable<FormAnswer> answers);
}

public interface IClinicalFormRepository
{
    Task<FormDefinition?> GetDefinitionAsync(Guid id, bool includeStructure = true, CancellationToken ct = default);
    Task<FormDefinition?> ResolveByChannelAsync(Guid clinicId, string code, FormChannel channel, bool includeStructure = true, CancellationToken ct = default);
    Task<List<FormDefinition>> ListChannelFormsAsync(Guid clinicId, FormChannel channel, bool includeStructure = true, CancellationToken ct = default);
    Task<int> GetMaxVersionAsync(Guid clinicId, string code, CancellationToken ct = default);
    Task<List<FormDefinition>> ListVersionsByCodeAsync(Guid clinicId, string code, bool includeStructure = false, CancellationToken ct = default);
    Task<List<FormDefinition>> ListClinicalCatalogAsync(Guid clinicId, Guid? specialistUserId, bool includePeerDrafts, CancellationToken ct = default);
    Task AddDefinitionAsync(FormDefinition form, CancellationToken ct = default);
    Task<ClinicalVisit?> GetOpenVisitAsync(Guid clinicId, Guid patientId, CancellationToken ct = default);
    Task<ClinicalVisit?> GetVisitAsync(Guid visitId, CancellationToken ct = default);
    Task AddVisitAsync(ClinicalVisit visit, CancellationToken ct = default);
    /// <summary>پاسخ‌های همهٔ نویسندگان یک جلسه — برای chart summary و گزارش (Include سنگین).</summary>
    Task<List<FormResponse>> ListVisitResponsesAsync(Guid visitId, CancellationToken ct = default);
    /// <summary>فقط stamp بدون Items/Sections — برای تطبیق فلت clinical summary.</summary>
    Task<List<FormResponse>> ListVisitResponseStampsAsync(Guid visitId, CancellationToken ct = default);
    /// <summary>یک پاسخ با Answers + Form.Items/Sections (AsSplitQuery) برای projector.</summary>
    Task<FormResponse?> GetResponseWithChartStructureAsync(Guid responseId, CancellationToken ct = default);
    Task<List<ClinicalChartSummaryReadModel>> ListClinicalSummaryReadModelsByVisitAsync(
        Guid visitId, CancellationToken ct = default);
    Task UpsertClinicalSummaryReadModelAsync(ClinicalChartSummaryReadModel row, CancellationToken ct = default);
    Task<List<Guid>> ListResponseIdsNeedingClinicalSummaryRebuildAsync(
        int schemaVersion, int take, CancellationToken ct = default);
    Task<List<Guid>> ListResponseIdsByFormIdAsync(Guid formId, CancellationToken ct = default);
    Task<FormResponse?> GetClinicalResponseAsync(Guid patientId, Guid formId, Guid authorUserId, Guid visitId, CancellationToken ct = default);
    Task<List<FormResponse>> ListVisitResponsesByAuthorAsync(Guid visitId, Guid authorUserId, CancellationToken ct = default);
    Task<List<FormResponse>> ListPeerResponsesAsync(Guid patientId, Guid excludeAuthorUserId, Guid? visitId, CancellationToken ct = default);
    Task AddResponseAsync(FormResponse response, CancellationToken ct = default);
    Task AddAnswerAsync(FormAnswer answer, CancellationToken ct = default);
    void RemoveAnswers(IEnumerable<FormAnswer> answers);
    Task<PatientConceptValue?> GetConceptAsync(Guid patientId, string system, string conceptKey, CancellationToken ct = default);
    Task<List<PatientConceptValue>> ListConceptsAsync(Guid patientId, CancellationToken ct = default);
    Task AddConceptAsync(PatientConceptValue value, CancellationToken ct = default);
}

public interface IEvidenceRepository
{
    Task AddDocumentGroupAsync(IntakeDocumentGroup group, CancellationToken ct = default);
    Task<IntakeDocumentGroup?> GetDocumentGroupAsync(Guid groupId, CancellationToken ct = default);
    void RemoveDocumentGroup(IntakeDocumentGroup group);
    Task<IntakeDocumentFile?> GetDocumentFileAsync(Guid fileId, CancellationToken ct = default);
    void RemoveDocumentFile(IntakeDocumentFile file);
    void RemovePhoto(PatientPhoto photo);
    Task<int> CountGroupsAsync(Guid patientId, CancellationToken ct = default);
    Task AddPhotoAsync(PatientPhoto photo, CancellationToken ct = default);
    Task AddGpsAsync(GpsPoint point, CancellationToken ct = default);
    Task AddFraudSessionAsync(FraudCaptureSession session, CancellationToken ct = default);
    Task<FraudCaptureSession?> GetFraudSessionAsync(Guid id, CancellationToken ct = default);
    /// <summary>نشست باز همان Owner برای جلوگیری از نشست یتیم در remount دوربین</summary>
    Task<FraudCaptureSession?> GetOpenFraudSessionAsync(Guid patientId, Guid userId, CancellationToken ct = default);
    Task AddEvidencePackageAsync(EvidencePackage package, CancellationToken ct = default);
    Task<EvidencePackage?> GetEvidencePackageAsync(Guid id, CancellationToken ct = default);
    Task<List<FraudCaptureSession>> ListFraudSessionsAsync(FraudReviewStatus? status, int take, CancellationToken ct = default);
    Task<List<GpsPoint>> ListGpsByPatientAsync(Guid patientId, int take, CancellationToken ct = default);
    Task<List<IntakeDocumentGroup>> ListDocumentGroupsByPatientAsync(Guid patientId, CancellationToken ct = default);
    /// <summary>فقط شمار فایل فعال — بدون Include باینری/ردیف فایل برای chart.</summary>
    Task<List<(Guid Id, Guid PatientId, string DocumentType, string TypeLabelFa, int FileCount)>>
        ListDocumentGroupSummariesByPatientAsync(Guid patientId, CancellationToken ct = default);
    Task<List<PatientPhoto>> ListPhotosByPatientAsync(Guid patientId, CancellationToken ct = default);
    Task<List<PatientPhoto>> ListPhotosBySessionAsync(Guid sessionId, CancellationToken ct = default);
    Task<PatientPhoto?> GetLatestPortraitAsync(Guid patientId, CancellationToken ct = default);
    Task<PatientPhoto?> GetPhotoAsync(Guid photoId, CancellationToken ct = default);
    Task<List<IntakeDocumentFile>> ListDocumentFilesByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken ct = default);
    Task<List<PatientPhoto>> ListPhotosByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken ct = default);
    Task<List<IntakeDocumentFile>> ListVaultDocumentFilesAsync(bool trashOnly, int take, CancellationToken ct = default);
    Task<List<PatientPhoto>> ListVaultPhotosAsync(bool trashOnly, int take, CancellationToken ct = default);
    /// <summary>برای گیت دانلود /api/files — جستجو با StorageKey</summary>
    Task<PatientPhoto?> FindPhotoByStorageKeyAsync(string storageKey, CancellationToken ct = default);
    Task<IntakeDocumentFile?> FindDocumentFileByStorageKeyAsync(string storageKey, CancellationToken ct = default);
}

public interface IPlatformRepository
{
    Task<PlatformSettings?> GetSettingsAsync(CancellationToken ct = default);
    Task AddSettingsAsync(PlatformSettings settings, CancellationToken ct = default);
    Task AddAuditAsync(PlatformAuditEntry entry, CancellationToken ct = default);
    Task<List<PlatformAuditEntry>> ListAuditAsync(int take, CancellationToken ct = default);
}

public interface ISmsCampaignTemplateRepository
{
    Task<SmsCampaignTemplate?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<SmsCampaignTemplate?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<List<SmsCampaignTemplate>> ListAsync(bool activeOnly, CancellationToken ct = default);
    Task AddAsync(SmsCampaignTemplate template, CancellationToken ct = default);
}

public interface IReportTemplateRepository
{
    Task<ReportTemplate?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<ReportTemplate?> GetByClinicAndCodeAsync(Guid clinicId, string code, int? version = null, CancellationToken ct = default);
    Task<List<ReportTemplate>> ListByClinicAsync(Guid clinicId, bool publishedOnly, CancellationToken ct = default);
    Task AddAsync(ReportTemplate template, CancellationToken ct = default);
}

public interface IStaffNoticeRepository
{
    Task AddAsync(StaffNotice notice, CancellationToken ct = default);
    Task<StaffNotice?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<StaffNotice?> FindOpenByKindPatientAsync(string kind, Guid patientId, CancellationToken ct = default);
    Task<List<StaffNotice>> ListAsync(
        string audienceRole, Guid? clinicId, bool? acknowledged, int take, CancellationToken ct = default);
}

public interface IApiAbuseRepository
{
    Task AddAsync(ApiAbuseIncident incident, CancellationToken ct = default);
    Task<ApiAbuseIncident?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<ApiAbuseIncident>> ListAsync(bool? acknowledged, int take, CancellationToken ct = default);
}

public interface IContractDayQuotaRepository
{
    Task<ContractDayQuota?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<ContractDayQuota?> GetByContractDateAsync(Guid contractId, DateOnly date, CancellationToken ct = default);
    Task<List<ContractDayQuota>> ListByContractAsync(Guid contractId, CancellationToken ct = default);
    Task AddAsync(ContractDayQuota row, CancellationToken ct = default);
    void Remove(ContractDayQuota row);
}

public interface IDayVisitStationRepository
{
    Task<DayVisitStation?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<DayVisitStation>> ListByPatientDateAsync(Guid patientId, DateOnly visitDate, CancellationToken ct = default);
    Task<List<DayVisitStation>> ListQueueAsync(
        Guid clinicId, string roomCode, DateOnly visitDate, CancellationToken ct = default);
    Task AddAsync(DayVisitStation row, CancellationToken ct = default);
}

public interface ICompanionLinkRepository
{
    Task<CompanionLink?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<CompanionLink?> FindAsync(Guid companionUserId, Guid patientId, CancellationToken ct = default);
    Task<List<CompanionLink>> ListByCompanionUserAsync(Guid companionUserId, CancellationToken ct = default);
    Task AddAsync(CompanionLink row, CancellationToken ct = default);
    void Remove(CompanionLink row);
}
