/*
 File: backend/src/Nabz.Api/Controllers/HisInsurancesController.cs
 Description: کاتالوگ بیمه HIS کلینیک — list/sync (UC-ADM-32)؛ Platform⊇Admin
 Parent Dependencies: IHisInsuranceService
 */

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Application.Interfaces;

namespace Nabz.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,Platform")]
[Route("api/clinics/{clinicId:guid}/his-insurances")]
public sealed class HisInsurancesController(IHisInsuranceService hisInsurances) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(Guid clinicId, [FromQuery] bool activeOnly = true, CancellationToken ct = default)
        => Ok(await hisInsurances.ListAsync(clinicId, activeOnly, ct));

    [HttpPost("sync")]
    public async Task<IActionResult> Sync(Guid clinicId, CancellationToken ct = default)
    {
        try
        {
            return Ok(await hisInsurances.SyncAsync(clinicId, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}
