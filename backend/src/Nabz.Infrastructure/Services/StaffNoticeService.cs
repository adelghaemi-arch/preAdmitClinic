/*
 File: backend/src/Nabz.Infrastructure/Services/StaffNoticeService.cs
 Description: اعلان داخلی برای Admin/Platform وقتی خلاصه پیش‌پذیرش در پرونده نیست
 Parent Dependencies: IStaffNoticeRepository, IUnitOfWork
 */

using Nabz.Application.Abstractions;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Domain.Entities;

namespace Nabz.Infrastructure.Services;

public sealed class StaffNoticeService(
    IStaffNoticeRepository notices,
    IUnitOfWork uow) : IStaffNoticeService
{
    public const string PreadmitMissingTitle = "خلاصه پیش‌پذیرش در پرونده نیست";
    public const string PreadmitMissingBody =
        "خلاصه پرسشنامه پیش‌پذیرش در وضعیت تحلیل اولیه بوده و در پرونده نیست.";

    public async Task EnsurePreadmitSummaryMissingAsync(
        Guid clinicId,
        Guid patientId,
        string patientDisplayName,
        CancellationToken ct = default)
    {
        var open = await notices.FindOpenByKindPatientAsync(
            StaffNoticeKinds.PreadmitSummaryMissing, patientId, ct);
        if (open is not null) return;

        var name = string.IsNullOrWhiteSpace(patientDisplayName) ? "بیمار" : patientDisplayName.Trim();
        await notices.AddAsync(new StaffNotice
        {
            ClinicId = clinicId,
            PatientId = patientId,
            Kind = StaffNoticeKinds.PreadmitSummaryMissing,
            Title = PreadmitMissingTitle,
            // نام بیمار در Title برای زنگ هدر؛ Body همان متن پرونده
            Body = $"{name}: {PreadmitMissingBody}",
            AudienceRoles = "Admin,Platform",
        }, ct);
        await uow.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<StaffNoticeDto>> ListAsync(
        string audienceRole,
        Guid? clinicId,
        bool? acknowledged = false,
        int take = 50,
        CancellationToken ct = default)
    {
        var list = await notices.ListAsync(
            audienceRole, clinicId, acknowledged, Math.Clamp(take, 1, 200), ct);
        return list.Select(n => new StaffNoticeDto(
            n.Id, n.CreatedAt, n.ClinicId, n.PatientId, n.Kind, n.Title, n.Body,
            n.AudienceRoles, n.Acknowledged)).ToList();
    }

    public async Task AcknowledgeAsync(Guid noticeId, Guid actingUserId, CancellationToken ct = default)
    {
        var row = await notices.GetByIdAsync(noticeId, ct)
            ?? throw new InvalidOperationException("اعلان یافت نشد.");
        if (row.Acknowledged) return;
        row.Acknowledged = true;
        row.AcknowledgedAt = DateTime.UtcNow;
        row.AcknowledgedByUserId = actingUserId;
        row.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
    }
}
