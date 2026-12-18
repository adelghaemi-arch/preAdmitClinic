/*
 File: backend/src/Nabz.V2.Api/SessionAuthenticationHandler.cs
 Description: Resolve opaque session through the authoritative service; never trust actor IDs from the request
 Parent Dependencies: Nabz.Application
*/
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Nabz.Application.V2;

public sealed class SessionAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, IAccessService access)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    internal static readonly object ActorKey = new();
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return AuthenticateResult.NoResult();
        var actor = await access.ResolveSessionAsync(header[7..], Context.RequestAborted);
        if (actor is null) return AuthenticateResult.Fail("invalid_session");
        Context.Items[ActorKey] = actor;
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, actor.AccountId.ToString(System.Globalization.CultureInfo.InvariantCulture)) };
        claims.AddRange(actor.Roles.Select(role => new Claim(ClaimTypes.Role, role.ToString())));
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name));
    }
}
