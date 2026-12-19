/*
 File: backend/src/Nabz.V2.Api/OperationsController.cs
 Description: Internal admission and process disposition endpoints
 Parent Dependencies: Nabz.Application
*/
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Application.V2;
[ApiController, Authorize, Route("api/v1")]
public sealed class OperationsController(IOperationsService service) : ControllerBase
{
    [HttpPost("admissions")]
    public Task<CommandResult<InternalAdmissionDto>> Admit([FromBody] AdmitEpisodeCommand command, CancellationToken ct) =>
        service.AdmitAsync((Actor)HttpContext.Items[SessionAuthenticationHandler.ActorKey]!, command, ct);
    [HttpPost("processes/end")]
    public Task<CommandResult<ProcessDto>> End([FromBody] EndProcessCommand command, CancellationToken ct) =>
        service.EndProcessAsync((Actor)HttpContext.Items[SessionAuthenticationHandler.ActorKey]!, command, ct);
}
