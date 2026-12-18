/*
 File: backend/src/Nabz.Infrastructure/Services/CompanionLinkService.cs
 Description: UC-CMP-02/07 · UC-OWN-17 — لینک QR+کدملی؛ دسترسی manage/follow
 Parent Dependencies: ICompanionLinkRepository, IPatientRepository, IUserRepository
 */

using Nabz.Application.Abstractions;
using Nabz.Application.Identity;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Domain.Entities;
using Nabz.Domain.Enums;

namespace Nabz.Infrastructure.Services;

public sealed class CompanionLinkService(
    ICompanionLinkRepository links,
    IPatientRepository patients,
    IUserRepository users,
    IUnitOfWork uow) : ICompanionLinkService
{
    private static readonly HashSet<string> AllowedRelationships = new(StringComparer.OrdinalIgnoreCase)
    {
        "self", "child", "parent", "spouse", "sibling", "relative", "other"
    };

    public async Task<IReadOnlyList<CompanionLinkDto>> ListMineAsync(
        Guid companionUserId, CancellationToken ct = default)
    {
        var rows = await links.ListByCompanionUserAsync(companionUserId, ct);
        return rows.Select(Map).ToList();
    }

    public async Task<CompanionLinkDto> LinkAsync(
        Guid companionUserId, LinkCompanionRequest request, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(companionUserId, ct)
            ?? throw new InvalidOperationException("کاربر یافت نشد.");

        var token = (request.QrToken ?? "").Trim();
        var nid = IranNationalId.Normalize(request.NationalId);
        if (token.Length == 0 || !IranNationalId.IsValid(nid))
            throw new InvalidOperationException("کد QR و کد ملی ۱۰ رقمی سلامتجو را وارد کنید.");

        var relationship = (request.Relationship ?? "other").Trim().ToLowerInvariant();
        if (!AllowedRelationships.Contains(relationship))
            relationship = "other";
        var permission = string.Equals(request.Permission, "manage", StringComparison.OrdinalIgnoreCase)
            ? "manage"
            : "follow";

        var patient = await patients.GetByQrTokenAsync(token, ct)
            ?? throw new InvalidOperationException("کد QR یا کد ملی با پرونده سلامتجو مطابقت ندارد.");
        if (!string.Equals(patient.Person?.NationalId, nid, StringComparison.Ordinal))
            throw new InvalidOperationException("کد QR یا کد ملی با پرونده سلامتجو مطابقت ندارد.");

        // self فقط وقتی هویت شخص همان پرونده است
        if (relationship == "self")
        {
            if (user.PersonId != patient.PersonId
                && !(patient.OwnerUserId is Guid oid && oid == companionUserId))
                throw new InvalidOperationException(
                    "اتصال به‌عنوان خود سلامتجو فقط برای حساب هویتی همان سلامتجو ممکن است.");
            permission = "manage";
        }

        var existing = await links.FindAsync(companionUserId, patient.Id, ct);
        if (existing is not null)
            throw new InvalidOperationException("این پرونده قبلاً به حساب شما متصل شده است.");

        var row = new CompanionLink
        {
            CompanionUserId = companionUserId,
            PatientId = patient.Id,
            Relationship = relationship,
            Permission = permission,
            VisJourney = true,
            VisClinicalIntake = relationship == "self"
        };
        await links.AddAsync(row, ct);
        await uow.SaveChangesAsync(ct);

        row.Patient = patient;
        return Map(row);
    }

    public async Task UnlinkAsync(Guid companionUserId, Guid patientId, CancellationToken ct = default)
    {
        var row = await links.FindAsync(companionUserId, patientId, ct)
            ?? throw new InvalidOperationException("لینک همراه یافت نشد.");
        links.Remove(row);
        await uow.SaveChangesAsync(ct);
    }

    public async Task<bool> CanManagePatientAsync(Guid userId, Guid patientId, CancellationToken ct = default)
    {
        var patient = await patients.GetByIdAsync(patientId, ct);
        if (patient is null) return false;
        if (patient.OwnerUserId == userId) return true;

        var roles = await users.ListRolesAsync(userId, ct);
        if (roles.Any(r => r.Role is AppRole.Admin or AppRole.Platform))
            return true;

        var link = await links.FindAsync(userId, patientId, ct);
        return link is not null
               && string.Equals(link.Permission, "manage", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<bool> CanAccessPatientAsync(Guid userId, Guid patientId, CancellationToken ct = default)
    {
        var patient = await patients.GetByIdAsync(patientId, ct);
        if (patient is null) return false;
        if (patient.OwnerUserId == userId) return true;

        var roles = await users.ListRolesAsync(userId, ct);
        if (roles.Any(r => r.Role is AppRole.Admin or AppRole.Platform or AppRole.Specialist))
            return true;

        return await links.FindAsync(userId, patientId, ct) is not null;
    }

    private static CompanionLinkDto Map(CompanionLink x)
    {
        var p = x.Patient?.Person;
        var name = p is null ? null : PersonName.Display(p.FirstName, p.LastName);
        return new CompanionLinkDto(
            x.Id,
            x.CompanionUserId,
            x.PatientId,
            x.Relationship,
            x.Permission,
            new CompanionVisibilityDto(
                x.VisJourney,
                x.VisResults,
                x.VisDiagnoses,
                x.VisMedications,
                x.VisAllergies,
                x.VisFamilyHistory,
                x.VisReports,
                x.VisClinicalIntake),
            name,
            p?.NationalId,
            x.Patient?.IntakeCompleted ?? false);
    }
}
