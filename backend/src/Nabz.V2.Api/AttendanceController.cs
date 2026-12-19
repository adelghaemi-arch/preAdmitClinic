/*
 File: backend/src/Nabz.V2.Api/AttendanceController.cs
 Description: Reception-authorized physical attendance endpoint
 Parent Dependencies: Nabz.Application
*/
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Application.V2;

[ApiController, Authorize, Route("api/v1")]
public sealed class AttendanceController(IAttendanceService service) : ControllerBase
{
    [HttpPost("attendance")]
    public Task<CommandResult<AttendanceDto>> Record([FromBody] RecordAttendanceCommand command, CancellationToken ct) =>
        service.RecordAsync((Actor)HttpContext.Items[SessionAuthenticationHandler.ActorKey]!, command, ct);
}
