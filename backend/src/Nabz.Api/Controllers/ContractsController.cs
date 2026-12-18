/*
 File: backend/src/Nabz.Api/Controllers/ContractsController.cs
 Description: قرارداد سازمانی؛ Platform⊇Admin برای mutate کلینیک؛ ناظر فقط قرارداد خود
 Parent Dependencies: IContractService, IPatientService, CurrentUserExtensions
 */

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Api.Auth;
using Nabz.Application.Common;
using Nabz.Application.Interfaces;

namespace Nabz.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/contracts")]
public sealed class ContractsController(
    IContractService contracts,
    IPatientService patients,
    IHisReceptionService hisReceptions,
    IContractScheduleService schedule,
    IDayOfVisitService dayVisits) : ControllerBase
{
    [Authorize(Roles = "Admin,Supervisor,Platform,Reception")]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid clinicId, CancellationToken ct)
    {
        var list = await contracts.ListByClinicAsync(clinicId, ct);
        // ناظر فقط قرارداد خودش را می‌بیند (ادمین/پلتفرم/پذیرش همهٔ کلینیک)
        if (User.IsInRole("Supervisor") && !User.IsInRole("Admin") && !User.IsInRole("Platform") && !User.IsInRole("Reception"))
        {
            var cid = User.GetContractId();
            list = list.Where(c => c.Id == cid).ToList();
        }
        return Ok(list);
    }

    [Authorize(Roles = "Admin,Supervisor,Platform,Reception")]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        if (User.IsInRole("Supervisor") && !User.IsInRole("Admin") && !User.IsInRole("Platform") && !User.IsInRole("Reception") && User.GetContractId() != id)
            return Forbid();
        var c = await contracts.GetAsync(id, ct);
        return c is null ? NotFound() : Ok(c);
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPost]
    public async Task<IActionResult> Create([FromQuery] Guid clinicId, [FromBody] CreateContractRequest body, CancellationToken ct)
        => Ok(await contracts.CreateAsync(clinicId, body, ct));

    // مشخصات پایه (عنوان/سازمان/بسته پیش‌فرض)؛ Code قفل؛ API و ناظر مسیر جدا دارند
    [Authorize(Roles = "Admin,Platform")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateContractRequest body, CancellationToken ct)
        => Ok(await contracts.UpdateAsync(id, body, ct));

    // UC-ADM-24 — فعال/غیرفعال با تأیید UI؛ Platform⊇Admin
    [Authorize(Roles = "Admin,Platform")]
    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, [FromBody] ContractStatusBody body, CancellationToken ct)
    {
        try
        {
            return Ok(await contracts.SetStatusAsync(id, body.IsActive, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    // UC-ADM-02 — خطای اعتبارسنجی دامنه باید ۴۰۰ باشد نه ۵۰۰ خام
    [Authorize(Roles = "Admin,Platform")]
    [HttpPut("{id:guid}/supervisor")]
    public async Task<IActionResult> Supervisor(Guid id, [FromBody] UpdateSupervisorRequest body, CancellationToken ct)
    {
        try
        {
            await contracts.UpdateSupervisorAsync(id, body, ct);
            return Ok(new { ok = true });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("{id:guid}/members/import")]
    public async Task<IActionResult> Import(Guid id, [FromBody] List<ImportMemberRequest> body, CancellationToken ct)
    {
        var result = await contracts.ImportMembersAsync(id, body, ct);
        return Ok(new
        {
            ok = true,
            imported = result.Imported,
            duplicates = result.Duplicates,
            rejected = result.Rejected,
            results = result.Results
        });
    }

    // Platform/Reception هم برای hydrate workspace / فیلتر صف members می‌خوانند (مثل List)
    [Authorize(Roles = "Admin,Supervisor,Platform,Reception")]
    [HttpGet("{id:guid}/members")]
    public async Task<IActionResult> Members(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = Paging.DefaultPageSize,
        [FromQuery] string? q = null,
        [FromQuery] bool all = false,
        CancellationToken ct = default)
    {
        // ناظر خالص فقط قرارداد خودش؛ Admin/Platform/Reception از چک ContractId مستثنی
        if (User.IsInRole("Supervisor") && !User.IsInRole("Admin") && !User.IsInRole("Platform") && !User.IsInRole("Reception")
            && User.GetContractId() != id)
            return Forbid();
        // all=true فقط برای عملیات گروهی (SMS) — UI لیست همیشه صفحه‌بندی می‌شود
        if (all)
            return Ok(await contracts.ListMembersAsync(id, ct));
        return Ok(await contracts.ListMembersPagedAsync(id, page, pageSize, q, ct));
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPut("{id:guid}/api")]
    public async Task<IActionResult> UpdateApi(Guid id, [FromBody] ApiBody body, CancellationToken ct)
    {
        await contracts.UpdateApiAsync(id, body.ApiEndpoint, body.ApiKey, ct);
        return Ok(new { ok = true });
    }

    // UC-ADM-34 — اتصال بعدی / قطع پیوند بیمه HIS
    [Authorize(Roles = "Admin,Platform")]
    [HttpPut("{id:guid}/his-insurance")]
    public async Task<IActionResult> LinkHisInsurance(Guid id, [FromBody] HisInsuranceLinkBody body, CancellationToken ct)
    {
        try
        {
            return Ok(await contracts.LinkHisInsuranceAsync(id, body.HisInsuranceExternalId, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    // UC-ADM-33 — همگام بیماران همان بیمه فقط به staging؛ بدون پیوند → ۴۰۰
    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("{id:guid}/members/sync-from-his-insurance")]
    public async Task<IActionResult> SyncMembersFromHisInsurance(Guid id, CancellationToken ct)
    {
        try
        {
            var result = await contracts.SyncMembersFromHisInsuranceAsync(id, ct);
            return Ok(new
            {
                ok = true,
                upserted = result.Upserted,
                matched = result.Matched,
                unmatched = result.Unmatched,
                inactive = result.Inactive,
                skipped = result.Skipped,
                rows = result.Rows
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    // فهرست staging بیماران بیمهٔ پیوندخورده
    [Authorize(Roles = "Admin,Platform")]
    [HttpGet("{id:guid}/his-patients")]
    public async Task<IActionResult> ListHisPatients(Guid id, CancellationToken ct)
    {
        try
        {
            return Ok(await contracts.ListHisPatientsAsync(id, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    // UC-ADM-35 موج ۲ — چهار سطل reconciliation فایل‌اول در برابر HIS
    [Authorize(Roles = "Admin,Platform")]
    [HttpGet("{id:guid}/his-reconciliation")]
    public async Task<IActionResult> GetHisReconciliation(Guid id, CancellationToken ct)
    {
        try
        {
            return Ok(await contracts.GetHisReconciliationAsync(id, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    // UC-ADM-35 — فقط Enrich عضو موجود رستر؛ ساخت عضو از HIS ممنوع
    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("{id:guid}/his-patients/apply")]
    public async Task<IActionResult> ApplyHisPatients(Guid id, [FromBody] HisPatientsApplyBody body, CancellationToken ct)
    {
        try
        {
            var result = await contracts.ApplyHisPatientsAsync(id, body.StagingIds ?? [], ct);
            return Ok(new
            {
                ok = true,
                applied = result.Applied,
                rejected = result.Rejected,
                results = result.Results
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    // UC-ADM-36 — تاریخچه پذیرش HIS؛ جدا از Enrich
    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("{id:guid}/his-receptions/sync")]
    public async Task<IActionResult> SyncHisReceptions(
        Guid id, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
    {
        try
        {
            var result = await hisReceptions.SyncAsync(id, from, to, ct);
            return Ok(new
            {
                ok = true,
                upserted = result.Upserted,
                skipped = result.Skipped,
                linkedPerson = result.LinkedPerson
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpGet("{id:guid}/his-receptions")]
    public async Task<IActionResult> ListHisReceptions(
        Guid id,
        [FromQuery] Guid? memberId,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] bool includeCancelled = false,
        CancellationToken ct = default)
    {
        try
        {
            return Ok(await hisReceptions.ListAsync(id, memberId, from, to, includeCancelled, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin,Supervisor,Platform")]
    [HttpPost("{id:guid}/sms")]
    public async Task<IActionResult> Sms(Guid id, [FromBody] SmsBody body, CancellationToken ct)
    {
        // ناظر خالص؛ Admin/Platform مثل ادمین کلینیک
        var asSupervisor = User.IsInRole("Supervisor") && !User.IsInRole("Admin") && !User.IsInRole("Platform");
        if (asSupervisor && User.GetContractId() != id)
            return Forbid();
        if (body.TemplateId == Guid.Empty)
            return BadRequest(new { error = "انتخاب قالب پیامک الزامی است." });
        try
        {
            var sent = await contracts.SendBulkSmsAsync(id, body.TemplateId, body.CampaignTitle, body.MemberIds, User.GetUserId(), asSupervisor, ct);
            return Ok(new { ok = true, sent });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPut("members/{memberId:guid}")]
    public async Task<IActionResult> UpdateMember(Guid memberId, [FromBody] ImportMemberRequest body, CancellationToken ct)
    {
        try
        {
            return Ok(await contracts.UpdateMemberAsync(memberId, body, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpDelete("members/{memberId:guid}")]
    public async Task<IActionResult> DeleteMember(Guid memberId, CancellationToken ct)
    {
        try
        {
            await contracts.DeleteMemberAsync(memberId, ct);
            return Ok(new { ok = true });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPut("members/{memberId:guid}/pathway")]
    public async Task<IActionResult> OverridePathway(Guid memberId, [FromBody] PathwayOverrideBody body, CancellationToken ct)
    {
        await contracts.OverrideMemberPathwayAsync(memberId, body.PathwayCode, body.PathwayTitle, ct);
        return Ok(new { ok = true });
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPut("members/{memberId:guid}/onboarding")]
    public async Task<IActionResult> Onboarding(Guid memberId, [FromBody] UpdateOnboardingRequest body, CancellationToken ct)
    {
        await contracts.UpdateMemberOnboardingAsync(memberId, body, ct);
        return Ok(new { ok = true });
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("members/{memberId:guid}/admit")]
    public async Task<IActionResult> Admit(Guid memberId, CancellationToken ct)
        => Ok(await patients.AdmitContractMemberAsync(memberId, ct));

    // —— UC-ADM-40/41 نوبت سقفی ——
    [Authorize(Roles = "Admin,Platform")]
    [HttpGet("{id:guid}/day-quotas")]
    public async Task<IActionResult> ListDayQuotas(Guid id, CancellationToken ct)
        => Ok(await schedule.ListQuotasAsync(id, ct));

    [Authorize(Roles = "Admin,Platform")]
    [HttpPut("{id:guid}/day-quotas")]
    public async Task<IActionResult> UpsertDayQuota(Guid id, [FromBody] UpsertDayQuotaRequest body, CancellationToken ct)
    {
        try { return Ok(await schedule.UpsertQuotaAsync(id, body, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpDelete("{id:guid}/day-quotas/{quotaId:guid}")]
    public async Task<IActionResult> RemoveDayQuota(Guid id, Guid quotaId, CancellationToken ct)
    {
        try
        {
            await schedule.RemoveQuotaAsync(id, quotaId, ct);
            return Ok(new { ok = true });
        }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPut("members/{memberId:guid}/pin-date")]
    public async Task<IActionResult> PinMemberDate(Guid memberId, [FromBody] PinMemberDateBody body, CancellationToken ct)
    {
        try
        {
            return Ok(await schedule.PinMemberDateAsync(memberId, body.Date, body.SendCallSms, ct));
        }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("{id:guid}/day-quotas/{quotaId:guid}/auto-schedule")]
    public async Task<IActionResult> RunAutoSchedule(
        Guid id, Guid quotaId, [FromQuery] bool sendCallSms = true, CancellationToken ct = default)
    {
        try { return Ok(await schedule.RunDayAutoScheduleAsync(id, quotaId, sendCallSms, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    /// <summary>موج ۷ — توزیع چندروزه روی سقف‌های آینده؛ بدون overwrite pinned.</summary>
    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("{id:guid}/day-quotas/auto-distribute-all")]
    public async Task<IActionResult> AutoDistributeAll(
        Guid id, [FromQuery] bool sendCallSms = true, CancellationToken ct = default)
    {
        try { return Ok(await schedule.AutoDistributeAllRemainingAsync(id, sendCallSms, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("{id:guid}/day-quotas/clear-auto")]
    public async Task<IActionResult> ClearAutoSchedule(Guid id, [FromBody] ClearAutoBody body, CancellationToken ct)
    {
        try { return Ok(new { cleared = await schedule.ClearDayAutoScheduleAsync(id, body.Date, ct) }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    /// <summary>UC-ADM-42 — ساخت itinerary روز پس از پذیرش.</summary>
    [Authorize(Roles = "Admin,Platform,Reception")]
    [HttpPost("members/{memberId:guid}/ensure-day-visit")]
    public async Task<IActionResult> EnsureDayVisit(Guid memberId, [FromQuery] DateOnly? date, CancellationToken ct)
    {
        try { return Ok(await dayVisits.EnsureDayItineraryForMemberAsync(memberId, date, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPut("{id:guid}/pathway-rules")]
    public async Task<IActionResult> PathwayRules(
        Guid id,
        [FromBody] List<PathwayRuleBody> body,
        [FromQuery] bool reapplyMembers = true,
        CancellationToken ct = default)
    {
        // reapplyMembers=false برای جابه‌جایی فقط‌اولویت؛ اعضا با recheck جابه‌جا می‌شوند
        var result = await contracts.SavePathwayRulesAsync(id, body.Select(r =>
            new PathwayRuleInput(r.Title, r.Gender, r.MinAge, r.MaxAge, r.JobCategory, r.PathwayCode, r.Priority, r.LibraryPathwayId)).ToList(), reapplyMembers, ct);
        return Ok(new { ok = true, recalculated = result.Recalculated, needsManual = result.NeedsManual });
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("{id:guid}/pathway-rules/attach")]
    public async Task<IActionResult> AttachPathwayLibrary(Guid id, [FromBody] AttachPathwayLibraryBody body, CancellationToken ct)
    {
        try
        {
            var result = await contracts.AttachLibraryPathwaysAsync(id, body.LibraryPathwayIds ?? [], ct);
            return Ok(new { ok = true, recalculated = result.Recalculated, needsManual = result.NeedsManual });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpDelete("{id:guid}/pathway-rules/{ruleId:guid}")]
    public async Task<IActionResult> DetachPathwayRule(Guid id, Guid ruleId, CancellationToken ct)
    {
        try
        {
            var result = await contracts.DetachPathwayRuleAsync(id, ruleId, ct);
            return Ok(new { ok = true, recalculated = result.Recalculated, needsManual = result.NeedsManual });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("{id:guid}/pathway-rules/recheck-preview")]
    public async Task<IActionResult> PathwayRecheckPreview(Guid id, CancellationToken ct)
    {
        try
        {
            return Ok(await contracts.PreviewPathwayRecheckAsync(id, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("{id:guid}/pathway-rules/recheck-apply")]
    public async Task<IActionResult> PathwayRecheckApply(Guid id, [FromBody] PathwayRecheckApplyRequest body, CancellationToken ct)
    {
        try
        {
            var result = await contracts.ApplyPathwayRecheckAsync(id, body.MemberIds ?? [], ct);
            return Ok(new { ok = true, applied = result.Applied, skipped = result.Skipped });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin,Supervisor,Platform")]
    [HttpGet("{id:guid}/funnel")]
    public async Task<IActionResult> Funnel(Guid id, CancellationToken ct)
    {
        if (User.IsInRole("Supervisor") && !User.IsInRole("Admin") && !User.IsInRole("Platform")
            && User.GetContractId() != id)
            return Forbid();
        return Ok(await contracts.GetFunnelStatsAsync(id, ct));
    }

    /// <summary>UC-ADM-26 — پاسخ submitted پرسشنامه برای PDF از قیف.</summary>
    [Authorize(Roles = "Admin,Platform")]
    [HttpGet("{id:guid}/members/{memberId:guid}/submitted-form")]
    public async Task<IActionResult> MemberSubmittedForm(Guid id, Guid memberId, CancellationToken ct)
    {
        try
        {
            var dto = await contracts.GetMemberSubmittedFormAsync(id, memberId, ct);
            return dto is null ? NotFound(new { ok = false, error = "پاسخ تکمیل‌شده یافت نشد." }) : Ok(dto);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { ok = false, error = ex.Message });
        }
    }

    /// <summary>UC-ADM-26 — دانلود PDF واقعی A4 از Chromium.</summary>
    [Authorize(Roles = "Admin,Platform")]
    [HttpGet("{id:guid}/members/{memberId:guid}/intake-pdf")]
    public async Task<IActionResult> MemberIntakePdf(
        Guid id, Guid memberId, [FromServices] IIntakePdfService intakePdf, CancellationToken ct)
    {
        try
        {
            var file = await intakePdf.GenerateMemberIntakePdfAsync(id, memberId, ct);
            return File(file.Content, file.ContentType, file.FileName);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { ok = false, error = ex.Message });
        }
    }

    /// <summary>UC-ADM-22 — آپلود لوگوی سازمان/بانک طرف‌قرارداد.</summary>
    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("{id:guid}/partner-logo")]
    [RequestSizeLimit(3_000_000)]
    public async Task<IActionResult> UploadPartnerLogo(Guid id, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { ok = false, error = "فایل لوگو خالی است." });
        try
        {
            await using var stream = file.OpenReadStream();
            var result = await contracts.UploadPartnerLogoAsync(id, stream, file.FileName, file.ContentType, ct);
            return Ok(new
            {
                ok = true,
                partnerLogoStorageKey = result.PartnerLogoStorageKey,
                fileName = result.FileName,
                contentType = result.ContentType,
                sizeBytes = result.SizeBytes
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { ok = false, error = ex.Message });
        }
    }

    [AllowAnonymous]
    [HttpGet("members/by-invite")]
    public async Task<IActionResult> ByInvite([FromQuery] string token, CancellationToken ct)
    {
        var m = await contracts.GetMemberByInviteTokenAsync(token, ct);
        return m is null ? NotFound() : Ok(m);
    }

    public record SmsBody(Guid TemplateId, string? CampaignTitle, List<Guid>? MemberIds);
    public record ApiBody(string? ApiEndpoint, string? ApiKey);
    public record HisInsuranceLinkBody(string? HisInsuranceExternalId);
    public record HisPatientsApplyBody(List<Guid>? StagingIds);
    public record PathwayOverrideBody(string PathwayCode, string PathwayTitle);
    public record PathwayRuleBody(string Title, string Gender, int? MinAge, int? MaxAge, string JobCategory, string PathwayCode, int Priority, Guid? LibraryPathwayId = null);
    public record AttachPathwayLibraryBody(List<Guid>? LibraryPathwayIds);
    public record ContractStatusBody(bool IsActive);
    public record PinMemberDateBody(DateOnly? Date, bool SendCallSms = false);
    public record ClearAutoBody(DateOnly Date);
}
