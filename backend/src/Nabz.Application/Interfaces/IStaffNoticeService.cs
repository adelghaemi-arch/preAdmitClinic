/*
 File: backend/src/Nabz.Application/Interfaces/IStaffNoticeService.cs
 Description: اعلان داخلی ادمین کلینیک / ادمین کل (خلاصه پیش‌پذیرش غایب)
 Parent Dependencies: StaffNotice
 */

namespace Nabz.Application.Interfaces;

public sealed record StaffNoticeDto(
    Guid Id,
    DateTime At,
    Guid? ClinicId,
    Guid? PatientId,
    string Kind,
    string Title,
    string Body,
    string AudienceRoles,
    bool Acknowledged);

public interface IStaffNoticeService
{
    /// <summary>
    /// اگر Intake تکمیل ولی پاسخ Submitted پیش‌پذیرش در پرونده نیست — یک اعلان باز (idempotent).
    /// </summary>
    Task EnsurePreadmitSummaryMissingAsync(
        Guid clinicId,
        Guid patientId,
        string patientDisplayName,
        CancellationToken ct = default);

    Task<IReadOnlyList<StaffNoticeDto>> ListAsync(
        string audienceRole,
        Guid? clinicId,
        bool? acknowledged = false,
        int take = 50,
        CancellationToken ct = default);

    Task AcknowledgeAsync(Guid noticeId, Guid actingUserId, CancellationToken ct = default);
}
