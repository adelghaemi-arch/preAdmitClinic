/*
 File: backend/src/Nabz.Application/Interfaces/IContractScheduleService.cs
 Description: UC-ADM-40/41 — سقف روزانه و پین/توزیع خودکار نوبت
 Parent Dependencies: —
 */

namespace Nabz.Application.Interfaces;

public record ContractDayQuotaDto(
    Guid Id,
    Guid ContractId,
    DateOnly Date,
    int TotalCap,
    string GenderFilter,
    int? MinAge,
    int? MaxAge,
    string FillFormula,
    string? Notes);

public record UpsertDayQuotaRequest(
    DateOnly Date,
    int TotalCap,
    string GenderFilter = "همه",
    int? MinAge = null,
    int? MaxAge = null,
    string FillFormula = "age_desc",
    string? Notes = null);

public record AutoScheduleResult(int FilledNow, int RemainingCap, int StillUnscheduled, int SmsSent = 0);

public record AutoDistributeAllResult(int TotalFilled, int StillUnscheduled, int SmsSent);

public interface IContractScheduleService
{
    Task<IReadOnlyList<ContractDayQuotaDto>> ListQuotasAsync(Guid contractId, CancellationToken ct = default);
    Task<ContractDayQuotaDto> UpsertQuotaAsync(Guid contractId, UpsertDayQuotaRequest request, CancellationToken ct = default);
    Task RemoveQuotaAsync(Guid contractId, Guid quotaId, CancellationToken ct = default);
    /// <summary>پین دستی یا قطع (date=null)؛ sendCallSms فقط با قالب و بدون FixedOtp.</summary>
    Task<ContractMemberDto> PinMemberDateAsync(
        Guid memberId, DateOnly? date, bool sendCallSms = false, CancellationToken ct = default);
    Task<AutoScheduleResult> RunDayAutoScheduleAsync(
        Guid contractId, Guid quotaId, bool sendCallSms = true, CancellationToken ct = default);
    Task<int> ClearDayAutoScheduleAsync(Guid contractId, DateOnly date, CancellationToken ct = default);
    /// <summary>توزیع روی همهٔ سقف‌های آینده به ترتیب تاریخ — بدون overwrite pinned.</summary>
    Task<AutoDistributeAllResult> AutoDistributeAllRemainingAsync(
        Guid contractId, bool sendCallSms = true, CancellationToken ct = default);
    /// <summary>
    /// اگر عضو هنوز unscheduled است، روی اولین سقف آینده با ظرفیت خالی قرار می‌گیرد.
    /// true = نوبت ست شد؛ false = تغییری نبود (از قبل نوبت داشت یا سقف مناسب نبود).
    /// </summary>
    Task<bool> TryPlaceUnscheduledMemberAsync(Guid memberId, CancellationToken ct = default);
}
