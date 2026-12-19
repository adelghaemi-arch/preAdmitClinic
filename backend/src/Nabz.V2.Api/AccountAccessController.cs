/*
 File: backend/src/Nabz.V2.Api/AccountAccessController.cs
 Description: Authenticated account and companion consent commands
 Parent Dependencies: Nabz.Application
*/
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Application.V2;

[ApiController, Authorize, Route("api/v1")]
public sealed class AccountAccessController(IAccountAccessService service) : ControllerBase
{
    private Actor Current => (Actor)HttpContext.Items[SessionAuthenticationHandler.ActorKey]!;
    [HttpPost("accounts")]
    public Task<CommandResult<AccountDto>> Provision([FromBody] ProvisionAccountCommand command, CancellationToken ct) =>
        service.ProvisionAsync(Current, command, ct);
    [HttpPost("companion-consents")]
    public Task<CommandResult<CompanionConsentDto>> Grant([FromBody] GrantCompanionCommand command, CancellationToken ct) =>
        service.GrantAsync(Current, command, ct);
    [HttpPost("companion-consents/revoke")]
    public Task<CommandResult<CompanionConsentDto>> Revoke([FromBody] RevokeCompanionCommand command, CancellationToken ct) =>
        service.RevokeAsync(Current, command, ct);
    [HttpPost("session/logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        // این هدر قبلاً توسط AuthenticationHandler به حساب معتبر نسبت داده شده است.
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return Unauthorized();
        await service.LogoutAsync(Current, header[7..], ct);
        return NoContent();
    }
}
