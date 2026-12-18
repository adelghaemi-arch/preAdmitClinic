/*
 File: backend/src/Nabz.Api/Controllers/HisCatalogController.cs
 Description: UC-ADM-38 کاتالوگ HIS؛ UC-ADM-39 sync/list نتیجهٔ مراجعه — Platform⊇Admin
 Parent Dependencies: IHisCatalogService, IHisReceptionResultService
 */

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Application.Interfaces;

namespace Nabz.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,Platform")]
[Route("api/clinics/{clinicId:guid}/his-catalog")]
public sealed class HisCatalogController(
    IHisCatalogService catalog,
    IHisReceptionResultService results) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        Guid clinicId,
        [FromQuery] string? kind = null,
        [FromQuery] bool activeOnly = true,
        CancellationToken ct = default)
        => Ok(await catalog.ListAsync(clinicId, kind, activeOnly, ct));

    [HttpPost("sync")]
    public async Task<IActionResult> Sync(Guid clinicId, CancellationToken ct = default)
    {
        try
        {
            return Ok(await catalog.SyncAsync(clinicId, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("reception-results")]
    public async Task<IActionResult> ListResults(
        Guid clinicId,
        [FromQuery] string externalReceptionId,
        CancellationToken ct = default)
        => Ok(await results.ListByReceptionAsync(clinicId, externalReceptionId ?? "", ct));

    [HttpPost("reception-results/sync")]
    public async Task<IActionResult> SyncResults(
        Guid clinicId,
        [FromQuery] string externalReceptionId,
        CancellationToken ct = default)
    {
        try
        {
            return Ok(await results.SyncForReceptionAsync(clinicId, externalReceptionId ?? "", ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}
