/*
 File: backend/src/Nabz.Api/Controllers/OpsRoomQueueController.cs
 Description: موج ۸ — صف اتاق + پذیرش/reorder/assign نوشتنی (Admin/Platform/Reception)
 Parent Dependencies: IDayOfVisitService
 */

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Api.Auth;
using Nabz.Application.Interfaces;

namespace Nabz.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/ops")]
public sealed class OpsRoomQueueController(IDayOfVisitService dayVisits) : ControllerBase
{
    /// <summary>فهرست صف اتاق — فقط‌خواندنی.</summary>
    [Authorize(Roles = "Admin,Platform,Specialist,Reception")]
    [HttpGet("room-queue")]
    public async Task<IActionResult> List(
        [FromQuery] Guid clinicId,
        [FromQuery] string roomCode,
        [FromQuery] DateOnly? date = null,
        CancellationToken ct = default)
        => Ok(await dayVisits.ListQueueAsync(clinicId, roomCode ?? "", date, ct));

    /// <summary>UC-RCP-03 — پذیرش روز از عضو قرارداد + itinerary.</summary>
    [Authorize(Roles = "Admin,Platform,Reception")]
    [HttpPost("checkin-new")]
    public async Task<IActionResult> CheckInNew([FromBody] OpsCheckInNewRequest body, CancellationToken ct)
    {
        try { return Ok(await dayVisits.CheckInNewAsync(body, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    /// <summary>UC-RCP-05 — جابه‌جایی ترتیب ایستگاه‌های روز.</summary>
    [Authorize(Roles = "Admin,Platform,Reception")]
    [HttpPost("patients/{patientId:guid}/reorder-stations")]
    public async Task<IActionResult> Reorder(
        Guid patientId, [FromBody] ReorderBody body, CancellationToken ct)
    {
        try
        {
            return Ok(await dayVisits.ReorderPatientStationsAsync(
                patientId, body.OrderedStationIds ?? [], ct));
        }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    /// <summary>UC-RCP-07 — ارجاع به اتاق پزشک.</summary>
    [Authorize(Roles = "Admin,Platform,Reception")]
    [HttpPost("patients/{patientId:guid}/assign-doctor-room")]
    public async Task<IActionResult> AssignDoctor(
        Guid patientId, [FromBody] AssignBody body, CancellationToken ct)
    {
        try
        {
            return Ok(await dayVisits.AssignDoctorRoomAsync(
                patientId, body.RoomCode ?? "", body.TitleFa, ct));
        }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    /// <summary>پذیرش — ایستگاه را انجام‌شده می‌زند؛ ایستگاه بعدی Waiting می‌شود.</summary>
    [Authorize(Roles = "Admin,Platform,Reception")]
    [HttpPost("stations/{stationId:guid}/complete")]
    public async Task<IActionResult> CompleteStation(Guid stationId, CancellationToken ct)
    {
        try { return Ok(await dayVisits.CompleteStationAsync(stationId, User.GetUserId(), ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    public record ReorderBody(IReadOnlyList<Guid>? OrderedStationIds);
    public record AssignBody(string? RoomCode, string? TitleFa = null);
}
