/*
 File: backend/src/Nabz.Api/Controllers/CompanionLinksController.cs
 Description: UC-CMP-02/10 · UC-OWN-17 — لیست/اتصال/قطع لینک همراه
 Parent Dependencies: ICompanionLinkService, CurrentUserExtensions
 */

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Api.Auth;
using Nabz.Application.Interfaces;

namespace Nabz.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/companion-links")]
public sealed class CompanionLinksController(ICompanionLinkService links) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<IActionResult> ListMine(CancellationToken ct)
        => Ok(await links.ListMineAsync(User.GetUserId(), ct));

    [HttpPost]
    public async Task<IActionResult> Link([FromBody] LinkCompanionRequest body, CancellationToken ct)
    {
        try { return Ok(await links.LinkAsync(User.GetUserId(), body, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpDelete("patients/{patientId:guid}")]
    public async Task<IActionResult> Unlink(Guid patientId, CancellationToken ct)
    {
        try
        {
            await links.UnlinkAsync(User.GetUserId(), patientId, ct);
            return Ok(new { ok = true });
        }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
}
