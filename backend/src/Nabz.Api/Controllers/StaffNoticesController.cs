/*
 File: backend/src/Nabz.Api/Controllers/StaffNoticesController.cs
 Description: فهرست و تأیید اعلان داخلی ادمین کلینیک / ادمین کل (UC-ADM-48 / UC-PLT-19)
 Parent Dependencies: IStaffNoticeService, IClinicService
 */

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Api.Auth;
using Nabz.Application.Interfaces;

namespace Nabz.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,Platform")]
[Route("api/staff-notices")]
public sealed class StaffNoticesController(
    IStaffNoticeService notices,
    IClinicService clinics) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] bool? acknowledged = false,
        [FromQuery] int take = 50,
        CancellationToken ct = default)
    {
        var isPlatform = User.IsInAppRole("Platform");
        var audience = isPlatform ? "Platform" : "Admin";
        Guid? clinicId = null;
        if (!isPlatform)
        {
            var current = await clinics.GetCurrentAsync(ct);
            clinicId = current?.Id;
        }

        return Ok(await notices.ListAsync(audience, clinicId, acknowledged, take, ct));
    }

    [HttpPost("{id:guid}/acknowledge")]
    public async Task<IActionResult> Acknowledge(Guid id, CancellationToken ct)
    {
        try
        {
            await notices.AcknowledgeAsync(id, User.GetUserId(), ct);
            return Ok(new { ok = true });
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new { ok = false, error = ex.Message });
        }
    }
}
