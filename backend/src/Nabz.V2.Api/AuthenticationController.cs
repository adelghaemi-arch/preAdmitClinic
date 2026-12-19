/*
 File: backend/src/Nabz.V2.Api/AuthenticationController.cs
 Description: Login and verified account invitation endpoints
 Parent Dependencies: Nabz.Application
*/
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nabz.Application.V2;

[ApiController, Route("api/v1")]
public sealed class AuthenticationController(IAuthenticationService service) : ControllerBase
{
    [Authorize, HttpPost("accounts/invitation")]
    public Task<InvitationDto> Invite([FromBody] InviteAccountCommand command, CancellationToken ct) =>
        service.InviteAsync((Actor)HttpContext.Items[SessionAuthenticationHandler.ActorKey]!, command, ct);

    [AllowAnonymous, EnableRateLimiting("login"), HttpPost("session/start")]
    public Task<StartLoginDto> Start([FromBody] StartLoginRequest request, CancellationToken ct) => service.StartAsync(request, ct);

    [AllowAnonymous, EnableRateLimiting("login"), HttpPost("session/finish")]
    public Task<SessionDto> Finish([FromBody] FinishLoginRequest request, CancellationToken ct) => service.FinishAsync(request, ct);
}
