/*
 File: backend/src/Nabz.Api/Controllers/ReportExecutionsController.cs
 Description: اجرای قطعی گزارش EMR — Specialist اجرا؛ Admin/Platform پیش‌نمایش با ACL
 Parent Dependencies: IReportExecutionService, CurrentUserExtensions
 */

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Api.Auth;
using Nabz.Application.Interfaces;

namespace Nabz.Api.Controllers;

[ApiController]
[Authorize(Roles = "Specialist,Admin,Platform")]
[Route("api/report-executions")]
public sealed class ReportExecutionsController(IReportExecutionService executions) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Execute([FromQuery] Guid clinicId, [FromBody] ExecuteReportRequest body, CancellationToken ct = default)
    {
        try
        {
            var actor = User.Identity?.Name ?? User.GetUserId().ToString();
            var roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
            return Ok(await executions.ExecuteAsync(clinicId, body, actor, roles, ct));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}
