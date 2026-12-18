/*
 File: backend/src/Nabz.Api/Controllers/PacsStudiesController.cs
 Description: UC-ADM-44 — مطالعات تصویر فقط‌خواندنی (اسکلت PACS)
 Parent Dependencies: IPacsStudyService
 */

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Application.Interfaces;

namespace Nabz.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/pacs/studies")]
public sealed class PacsStudiesController(IPacsStudyService pacs) : ControllerBase
{
    [Authorize(Roles = "Specialist,Admin,Platform,Owner")]
    [HttpGet("patients/{patientId:guid}")]
    public async Task<IActionResult> ByPatient(Guid patientId, CancellationToken ct)
        => Ok(await pacs.ListByPatientAsync(patientId, ct));

    [Authorize(Roles = "Admin,Platform")]
    [HttpGet]
    public async Task<IActionResult> ByClinic([FromQuery] Guid clinicId, [FromQuery] int take = 100, CancellationToken ct = default)
        => Ok(await pacs.ListByClinicAsync(clinicId, take, ct));
}
