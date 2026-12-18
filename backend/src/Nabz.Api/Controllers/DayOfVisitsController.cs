/*
 File: backend/src/Nabz.Api/Controllers/DayOfVisitsController.cs
 Description: UC-OWN-15 چک‌این؛ UC-SPC-24 فراخوان تک‌اتاق؛ صف اتاق
 Parent Dependencies: IDayOfVisitService, CurrentUserExtensions
 */

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Api.Auth;
using Nabz.Application.Interfaces;

namespace Nabz.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/day-visits")]
public sealed class DayOfVisitsController(IDayOfVisitService dayVisits) : ControllerBase
{
    [Authorize(Roles = "Specialist,Admin,Platform,Reception")]
    [HttpGet("queue")]
    public async Task<IActionResult> Queue(
        [FromQuery] Guid clinicId,
        [FromQuery] string roomCode,
        [FromQuery] DateOnly? date = null,
        CancellationToken ct = default)
        => Ok(await dayVisits.ListQueueAsync(clinicId, roomCode ?? "", date, ct));

    /// <summary>فهرست ایستگاه روز — Owner/Specialist/Admin/Platform/Reception.</summary>
    [Authorize(Roles = "Owner,Specialist,Admin,Platform,Reception")]
    [HttpGet("patients/{patientId:guid}")]
    public async Task<IActionResult> ListPatient(
        Guid patientId, [FromQuery] DateOnly? date = null, CancellationToken ct = default)
        => Ok(await dayVisits.ListByPatientAsync(patientId, date, ct));

    /// <summary>UC-OWN-15 / UC-CMP-07 — اعلام حضور؛ گارد manage در Service.</summary>
    [Authorize(Roles = "Owner,Admin,Platform,Reception")]
    [HttpPost("stations/{stationId:guid}/check-in")]
    public async Task<IActionResult> CheckIn(Guid stationId, CancellationToken ct)
    {
        try { return Ok(await dayVisits.CheckInAsync(stationId, User.GetUserId(), ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [Authorize(Roles = "Specialist,Admin,Platform")]
    [HttpPost("stations/{stationId:guid}/call")]
    public async Task<IActionResult> Call(Guid stationId, CancellationToken ct)
    {
        try { return Ok(await dayVisits.CallAsync(stationId, User.GetUserId(), ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
}
