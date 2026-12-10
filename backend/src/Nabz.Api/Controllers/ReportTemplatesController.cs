/*
 File: backend/src/Nabz.Api/Controllers/ReportTemplatesController.cs
 Description: قالب گزارش EMR — mutate ادمین؛ فهرست published برای پزشک (UC-ADM-28/29، UC-SPC-14)
 Parent Dependencies: IReportTemplateService, CurrentUserExtensions
 */

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Api.Auth;
using Nabz.Application.Interfaces;
using Nabz.Domain.Enums;

namespace Nabz.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/report-templates")]
public sealed class ReportTemplatesController(IReportTemplateService templates) : ControllerBase
{
    /// <summary>
    /// پزشک فقط Published می‌بیند؛ ادمین/پلتفرم همه یا فیلتر publishedOnly.
    /// </summary>
    [Authorize(Roles = "Specialist,Admin,Platform")]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid clinicId, [FromQuery] bool publishedOnly = false, CancellationToken ct = default)
    {
        // Specialist نباید Draft ببیند — حتی اگر publishedOnly=false بفرستد
        var forcePublished = User.IsInRole(nameof(AppRole.Specialist))
            && !User.IsInRole(nameof(AppRole.Admin))
            && !User.IsInRole(nameof(AppRole.Platform));
        return Ok(await templates.ListAsync(clinicId, publishedOnly || forcePublished, ct));
    }

    [Authorize(Roles = "Specialist,Admin,Platform")]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, [FromQuery] Guid clinicId, CancellationToken ct = default)
    {
        var row = await templates.GetAsync(clinicId, id, ct);
        if (row is null) return NotFound();
        var specialistOnly = User.IsInRole(nameof(AppRole.Specialist))
            && !User.IsInRole(nameof(AppRole.Admin))
            && !User.IsInRole(nameof(AppRole.Platform));
        // پزشک فقط قالب منتشرشده را برای اجرا می‌خواند
        if (specialistOnly && row.Status != ReportTemplateStatus.Published)
            return NotFound();
        return Ok(row);
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPost]
    public async Task<IActionResult> Upsert([FromQuery] Guid clinicId, [FromBody] UpsertReportTemplateRequest body, CancellationToken ct = default)
    {
        try
        {
            var actor = User.Identity?.Name ?? User.GetUserId().ToString();
            return Ok(await templates.UpsertAsync(clinicId, body, actor, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, [FromQuery] Guid clinicId, CancellationToken ct = default)
    {
        try
        {
            var actor = User.Identity?.Name ?? User.GetUserId().ToString();
            return Ok(await templates.PublishAsync(clinicId, id, actor, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}
