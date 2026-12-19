/*
 File: backend/src/Nabz.V2.Api/AppointmentController.cs
 Description: Reception appointment booking and cancellation endpoints
 Parent Dependencies: Nabz.Application
*/
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Application.V2;

[ApiController, Authorize, Route("api/v1/appointments")]
public sealed class AppointmentController(IAppointmentService service) : ControllerBase
{
    [HttpPost]
    public Task<CommandResult<AppointmentDto>> Book([FromBody] BookAppointmentCommand command, CancellationToken ct) =>
        service.BookAsync((Actor)HttpContext.Items[SessionAuthenticationHandler.ActorKey]!, command, ct);

    [HttpPost("cancel")]
    public Task<CommandResult<AppointmentDto>> Cancel([FromBody] CancelAppointmentCommand command, CancellationToken ct) =>
        service.CancelAsync((Actor)HttpContext.Items[SessionAuthenticationHandler.ActorKey]!, command, ct);
}
