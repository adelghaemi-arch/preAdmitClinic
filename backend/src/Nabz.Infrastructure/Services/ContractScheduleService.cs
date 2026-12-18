/*
 File: backend/src/Nabz.Infrastructure/Services/ContractScheduleService.cs
 Description: UC-ADM-40/41 — سقف روزانه، پین، توزیع؛ SMS قالبی فراخوان (موج ۷)
 Parent Dependencies: IContractRepository, ISmsSender, AuthOptions
 */

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nabz.Application.Abstractions;
using Nabz.Application.Identity;
using Nabz.Application.Interfaces;
using Nabz.Application.Interfaces.Repositories;
using Nabz.Application.Options;
using Nabz.Application.Sms;
using Nabz.Domain.Entities;
using Nabz.Domain.Enums;

namespace Nabz.Infrastructure.Services;

public sealed class ContractScheduleService(
    IContractRepository contracts,
    IContractDayQuotaRepository quotas,
    IClinicRepository clinics,
    ISmsSender sms,
    IUnitOfWork uow,
    IOptions<AuthOptions> authOptions,
    IOptions<KavenegarOptions> kavenegarOptions,
    ILogger<ContractScheduleService> logger) : IContractScheduleService
{
    public async Task<IReadOnlyList<ContractDayQuotaDto>> ListQuotasAsync(Guid contractId, CancellationToken ct = default)
    {
        _ = await contracts.GetByIdAsync(contractId, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        var rows = await quotas.ListByContractAsync(contractId, ct);
        return rows.OrderBy(x => x.Date).Select(Map).ToList();
    }

    public async Task<ContractDayQuotaDto> UpsertQuotaAsync(
        Guid contractId, UpsertDayQuotaRequest request, CancellationToken ct = default)
    {
        _ = await contracts.GetByIdAsync(contractId, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");

        var gender = request.GenderFilter is "مرد" or "زن" ? request.GenderFilter : "همه";
        var formula = request.FillFormula is "onboarded_first" or "roster_order" or "department_balanced"
            ? request.FillFormula
            : "age_desc";
        var cap = Math.Clamp(request.TotalCap, 1, 5000);

        var existing = await quotas.GetByContractDateAsync(contractId, request.Date, ct);
        if (existing is null)
        {
            existing = new ContractDayQuota { ContractId = contractId, Date = request.Date };
            await quotas.AddAsync(existing, ct);
        }

        existing.TotalCap = cap;
        existing.GenderFilter = gender;
        existing.MinAge = request.MinAge;
        existing.MaxAge = request.MaxAge;
        existing.FillFormula = formula;
        existing.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        existing.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return Map(existing);
    }

    public async Task RemoveQuotaAsync(Guid contractId, Guid quotaId, CancellationToken ct = default)
    {
        var row = await quotas.GetByIdAsync(quotaId, ct)
            ?? throw new InvalidOperationException("سقف روز یافت نشد.");
        if (row.ContractId != contractId)
            throw new InvalidOperationException("سقف به این قرارداد تعلق ندارد.");
        quotas.Remove(row);
        await uow.SaveChangesAsync(ct);
    }

    public async Task<ContractMemberDto> PinMemberDateAsync(
        Guid memberId, DateOnly? date, bool sendCallSms = false, CancellationToken ct = default)
    {
        var member = await contracts.GetMemberByIdAsync(memberId, ct)
            ?? throw new InvalidOperationException("عضو یافت نشد.");

        if (date is null)
        {
            member.ScheduledVisitDate = null;
            member.AppointmentStatus = ContractAppointmentStatuses.Unscheduled;
        }
        else
        {
            member.ScheduledVisitDate = date;
            member.AppointmentStatus = ContractAppointmentStatuses.Pinned;
        }
        member.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);

        if (sendCallSms && date is not null)
            await TrySendScheduleSmsAsync([member], ct);

        return MapMember(member);
    }

    public async Task<AutoScheduleResult> RunDayAutoScheduleAsync(
        Guid contractId, Guid quotaId, bool sendCallSms = true, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, includeMembers: true, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        var quota = await quotas.GetByIdAsync(quotaId, ct)
            ?? throw new InvalidOperationException("سقف روز یافت نشد.");
        if (quota.ContractId != contractId)
            throw new InvalidOperationException("سقف به این قرارداد تعلق ندارد.");

        var members = contract.Members.ToList();
        var already = members.Count(m =>
            m.ScheduledVisitDate == quota.Date
            && m.AppointmentStatus is not ContractAppointmentStatuses.Unscheduled);
        var remaining = Math.Max(0, quota.TotalCap - already);

        var candidates = members
            .Where(m => m.AppointmentStatus == ContractAppointmentStatuses.Unscheduled)
            .Where(m => MatchesQuota(m, quota))
            .ToList();

        candidates = SortCandidates(candidates, quota.FillFormula);
        var filledMembers = new List<ContractMember>();
        foreach (var m in candidates.Take(remaining))
        {
            m.ScheduledVisitDate = quota.Date;
            m.AppointmentStatus = ContractAppointmentStatuses.AutoScheduled;
            m.UpdatedAt = DateTime.UtcNow;
            filledMembers.Add(m);
        }

        await uow.SaveChangesAsync(ct);
        var smsSent = 0;
        if (sendCallSms && filledMembers.Count > 0)
            smsSent = await TrySendScheduleSmsAsync(filledMembers, ct);

        var still = members.Count(m => m.AppointmentStatus == ContractAppointmentStatuses.Unscheduled);
        return new AutoScheduleResult(filledMembers.Count, Math.Max(0, remaining - filledMembers.Count), still, smsSent);
    }

    public async Task<int> ClearDayAutoScheduleAsync(Guid contractId, DateOnly date, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(contractId, includeMembers: true, ct: ct)
            ?? throw new InvalidOperationException("قرارداد یافت نشد.");
        var cleared = 0;
        foreach (var m in contract.Members.Where(x =>
                     x.ScheduledVisitDate == date
                     && x.AppointmentStatus == ContractAppointmentStatuses.AutoScheduled))
        {
            m.ScheduledVisitDate = null;
            m.AppointmentStatus = ContractAppointmentStatuses.Unscheduled;
            m.UpdatedAt = DateTime.UtcNow;
            cleared++;
        }
        await uow.SaveChangesAsync(ct);
        return cleared;
    }

    public async Task<AutoDistributeAllResult> AutoDistributeAllRemainingAsync(
        Guid contractId, bool sendCallSms = true, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var rows = await quotas.ListByContractAsync(contractId, ct);
        var future = rows.Where(q => q.Date >= today).OrderBy(q => q.Date).ToList();
        var totalFilled = 0;
        var smsTotal = 0;
        AutoScheduleResult? last = null;
        foreach (var q in future)
        {
            last = await RunDayAutoScheduleAsync(contractId, q.Id, sendCallSms, ct);
            totalFilled += last.FilledNow;
            smsTotal += last.SmsSent;
        }
        return new AutoDistributeAllResult(totalFilled, last?.StillUnscheduled ?? 0, smsTotal);
    }

    public async Task<bool> TryPlaceUnscheduledMemberAsync(Guid memberId, CancellationToken ct = default)
    {
        var member = await contracts.GetMemberByIdAsync(memberId, ct);
        if (member is null) return false;

        var status = string.IsNullOrWhiteSpace(member.AppointmentStatus)
            ? (member.ScheduledVisitDate is null
                ? ContractAppointmentStatuses.Unscheduled
                : ContractAppointmentStatuses.Pinned)
            : member.AppointmentStatus;
        if (status != ContractAppointmentStatuses.Unscheduled || member.ScheduledVisitDate is not null)
            return false;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dayQuotas = (await quotas.ListByContractAsync(member.ContractId, ct))
            .Where(q => q.Date >= today)
            .OrderBy(q => q.Date)
            .ToList();
        if (dayQuotas.Count == 0) return false;

        var contract = await contracts.GetByIdAsync(member.ContractId, includeMembers: true, ct: ct);
        if (contract is null) return false;
        var members = contract.Members.ToList();

        foreach (var quota in dayQuotas)
        {
            if (!MatchesQuota(member, quota)) continue;
            var already = members.Count(m =>
                m.ScheduledVisitDate == quota.Date
                && m.AppointmentStatus is not ContractAppointmentStatuses.Unscheduled);
            if (already >= quota.TotalCap) continue;

            member.ScheduledVisitDate = quota.Date;
            member.AppointmentStatus = ContractAppointmentStatuses.AutoScheduled;
            member.UpdatedAt = DateTime.UtcNow;
            await uow.SaveChangesAsync(ct);
            logger.LogInformation(
                "نوبت خودکار پس از پیش‌پذیرش: member={MemberId} date={Date}",
                memberId, quota.Date);
            return true;
        }

        return false;
    }

    /// <summary>قالب فراخوان روز — FixedOtp = بدون ارسال واقعی.</summary>
    private async Task<int> TrySendScheduleSmsAsync(IReadOnlyList<ContractMember> members, CancellationToken ct)
    {
        var auth = authOptions.Value;
        if (auth.HasFixedOtp) return members.Count; // bypass — شمارش منطقی بدون درگاه

        var kav = kavenegarOptions.Value;
        var template = string.IsNullOrWhiteSpace(kav.InviteTemplate) ? null : kav.InviteTemplate.Trim();
        if (template is null)
        {
            logger.LogWarning("قالب فراخوان/دعوت پیکربندی نشده؛ SMS نوبت ارسال نشد.");
            return 0;
        }

        var clinic = await clinics.GetCurrentAsync(ct);
        var provider = clinic?.SmsProvider ?? ClinicSmsProvider.None;
        if (provider == ClinicSmsProvider.None && kav.IsConfigured)
            provider = ClinicSmsProvider.Kavenegar;
        if (provider != ClinicSmsProvider.Kavenegar)
        {
            logger.LogWarning("SMS نوبت فقط با کاوه‌نگار قالبی پشتیبانی می‌شود.");
            return 0;
        }

        var sent = 0;
        foreach (var m in members)
        {
            if (m.Person is null || !RosterCompleteness.IsActivityReady(m.Person)) continue;
            try
            {
                var dateFa = m.ScheduledVisitDate?.ToString("yyyy-MM-dd") ?? "";
                var name = PersonName.Display(m.Person.FirstName, m.Person.LastName);
                await sms.SendTemplateAsync(
                    m.Person.Mobile,
                    template,
                    new[] { dateFa, name },
                    ct);
                sent++;
                m.LastSmsAt = DateTime.UtcNow;
                m.SmsInviteCount++;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "SMS نوبت به {Phone} ناموفق", m.Person.Mobile);
            }
        }
        if (sent > 0) await uow.SaveChangesAsync(ct);
        return sent;
    }

    private static bool MatchesQuota(ContractMember m, ContractDayQuota q)
    {
        var gender = m.Person?.Gender;
        if (q.GenderFilter is "مرد" or "زن" && !string.Equals(gender, q.GenderFilter, StringComparison.Ordinal))
            return false;
        var age = AgeCalculator.FromBirthDate(m.Person?.BirthDate);
        if (q.MinAge is int min && age is int a1 && a1 < min) return false;
        if (q.MaxAge is int max && age is int a2 && a2 > max) return false;
        return true;
    }

    private static List<ContractMember> SortCandidates(List<ContractMember> list, string formula)
        => formula switch
        {
            "onboarded_first" => list
                .OrderByDescending(m => m.ProfileCompletedAt.HasValue)
                .ThenBy(m => m.CreatedAt)
                .ToList(),
            "roster_order" => list.OrderBy(m => m.CreatedAt).ToList(),
            "department_balanced" => list
                .OrderBy(m => m.Department ?? "")
                .ThenByDescending(m => AgeCalculator.FromBirthDate(m.Person?.BirthDate) ?? 0)
                .ToList(),
            _ => list.OrderByDescending(m => AgeCalculator.FromBirthDate(m.Person?.BirthDate) ?? 0).ToList()
        };

    private static ContractDayQuotaDto Map(ContractDayQuota x) =>
        new(x.Id, x.ContractId, x.Date, x.TotalCap, x.GenderFilter, x.MinAge, x.MaxAge, x.FillFormula, x.Notes);

    private static ContractMemberDto MapMember(ContractMember m)
    {
        var p = m.Person!;
        var status = string.IsNullOrWhiteSpace(m.AppointmentStatus)
            ? (m.ScheduledVisitDate is null
                ? ContractAppointmentStatuses.Unscheduled
                : ContractAppointmentStatuses.Pinned)
            : m.AppointmentStatus;
        return new(
            m.Id, m.ContractId,
            p.FirstName, p.LastName, PersonName.Display(p.FirstName, p.LastName),
            p.NationalId ?? "", p.Mobile,
            p.BirthDate, AgeCalculator.FromBirthDate(p.BirthDate), p.Gender,
            m.MaritalStatus, m.Department, m.JobCategory, m.PersonnelCode,
            m.OnboardingStage.ToString(), m.AssignedPathwayCode, m.AssignedPathwayTitle,
            m.MatchedPathwayTitle, m.ManualPathwayOverride, m.LinkedPatientId, m.InviteToken,
            m.SmsInviteCount, m.LastSmsAt, m.ProfileProgressPct, m.AbandonedAtStep, m.ProfileCompletedAt,
            "None", false, p.FatherName, m.ScheduledVisitDate, status);
    }
}
