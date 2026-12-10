/*
 File: backend/src/Nabz.Api/Controllers/ClinicalFormsController.cs
 Description: API فرم بالینی — تعریف، visit، صف، draft/submit، peer، hydrate
 Parent Dependencies: IClinicalFormService, CurrentUserExtensions
 */

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Api.Auth;
using Nabz.Application.Interfaces;
using Nabz.Domain.Enums;

namespace Nabz.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/clinical-forms")]
public sealed class ClinicalFormsController(IClinicalFormService clinical) : ControllerBase
{
    private bool AsClinicAdmin => User.IsInRole("Admin") || User.IsInRole("Platform");

    [Authorize(Roles = "Admin,Specialist,Platform")]
    [HttpGet("definitions")]
    public async Task<IActionResult> ListDefinitions([FromQuery] Guid clinicId, CancellationToken ct)
        => Ok(await clinical.ListDefinitionsAsync(clinicId, User.GetUserId(), AsClinicAdmin, ct));

    [Authorize(Roles = "Admin,Specialist,Platform")]
    [HttpGet("definitions/{id:guid}")]
    public async Task<IActionResult> GetStructure(Guid id, CancellationToken ct)
    {
        var f = await clinical.GetStructureAsync(id, ct);
        return f is null ? NotFound() : Ok(f);
    }

    [Authorize(Roles = "Admin,Specialist,Platform")]
    [HttpPost("definitions")]
    public async Task<IActionResult> UpsertDefinition([FromQuery] Guid clinicId, [FromBody] ClinicalUpsertBody body, CancellationToken ct)
    {
        // پزشک فقط فرم اختصاصی؛ ادمین/پلتفرم فرم کلینیک
        if (!AsClinicAdmin && (User.IsInRole("Specialist") is false))
            return Forbid();
        return Ok(await clinical.UpsertDefinitionAsync(
            clinicId, User.GetUserId(), AsClinicAdmin,
            body.FormId, body.Code, body.Title, body.WarningText, body.TargetAudienceJson ?? "{}",
            body.SortOrder, body.SpecialtyTagsJson, ct));
    }

    [Authorize(Roles = "Admin,Specialist,Platform")]
    [HttpPut("definitions/{id:guid}/structure")]
    public async Task<IActionResult> UpsertStructure(Guid id, [FromBody] ClinicalStructureBody body, CancellationToken ct)
    {
        await clinical.UpsertStructureAsync(id, User.GetUserId(), AsClinicAdmin, body.Sections, body.Items, ct);
        return Ok(new { ok = true });
    }

    [Authorize(Roles = "Admin,Specialist,Platform")]
    [HttpPost("definitions/{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, CancellationToken ct)
    {
        await clinical.PublishAsync(id, User.GetUserId(), AsClinicAdmin, ct);
        return Ok(new { ok = true });
    }

    [Authorize(Roles = "Specialist")]
    [HttpPost("visits")]
    public async Task<IActionResult> EnsureVisit([FromBody] ClinicalVisitBody body, CancellationToken ct)
        => Ok(await clinical.EnsureOpenVisitAsync(body.ClinicId, body.PatientId, User.GetUserId(), ct));

    [Authorize(Roles = "Specialist")]
    [HttpGet("visits/current")]
    public async Task<IActionResult> CurrentVisit([FromQuery] Guid clinicId, [FromQuery] Guid patientId, CancellationToken ct)
    {
        var v = await clinical.GetCurrentVisitAsync(clinicId, patientId, ct);
        return v is null ? NotFound() : Ok(v);
    }

    [Authorize(Roles = "Specialist")]
    [HttpPost("visits/{id:guid}/close")]
    public async Task<IActionResult> CloseVisit(Guid id, CancellationToken ct)
        => Ok(await clinical.CloseVisitAsync(id, User.GetUserId(), ct));

    [Authorize(Roles = "Specialist")]
    [HttpGet("patients/{patientId:guid}/form-queue")]
    public async Task<IActionResult> FormQueue(
        Guid patientId, [FromQuery] Guid clinicId, [FromQuery] Guid visitId, CancellationToken ct)
        => Ok(await clinical.GetFormQueueAsync(clinicId, patientId, User.GetUserId(), visitId, ct));

    [Authorize(Roles = "Specialist")]
    [HttpPost("responses")]
    public async Task<IActionResult> SaveResponse([FromBody] ClinicalSaveResponseBody body, CancellationToken ct)
    {
        var status = string.Equals(body.Status, "Submitted", StringComparison.OrdinalIgnoreCase)
            ? FormResponseStatus.Submitted
            : FormResponseStatus.Draft;
        return Ok(await clinical.SaveResponseAsync(
            body.PatientId, body.FormId, body.VisitId, User.GetUserId(),
            status, body.Answers ?? [], body.IncludeAudienceHidden, ct));
    }

    [Authorize(Roles = "Specialist")]
    [HttpGet("responses/mine")]
    public async Task<IActionResult> MyResponse(
        [FromQuery] Guid patientId, [FromQuery] Guid formId, [FromQuery] Guid visitId, CancellationToken ct)
    {
        var r = await clinical.GetMyResponseAsync(patientId, formId, visitId, User.GetUserId(), ct);
        return r is null ? NotFound() : Ok(r);
    }

    [Authorize(Roles = "Specialist")]
    [HttpGet("responses/peers")]
    public async Task<IActionResult> PeerResponses(
        [FromQuery] Guid patientId, [FromQuery] Guid? visitId, CancellationToken ct)
        => Ok(await clinical.ListPeerResponsesAsync(patientId, User.GetUserId(), visitId, ct));

    [Authorize(Roles = "Specialist")]
    [HttpGet("hydrate")]
    public async Task<IActionResult> Hydrate(
        [FromQuery] Guid formId, [FromQuery] Guid patientId, [FromQuery] Guid visitId, CancellationToken ct)
        => Ok(await clinical.HydrateAsync(formId, patientId, visitId, User.GetUserId(), ct));
}

public sealed record ClinicalStructureBody(List<FormSectionUpsert> Sections, List<FormItemUpsert> Items);

public sealed record ClinicalUpsertBody(
    Guid? FormId, string Code, string Title, string? WarningText, string? TargetAudienceJson, int? SortOrder,
    string? SpecialtyTagsJson = null);

public sealed record ClinicalVisitBody(Guid ClinicId, Guid PatientId);

public sealed record ClinicalSaveResponseBody(
    Guid PatientId, Guid FormId, Guid VisitId, string Status, List<FormAnswerInput>? Answers,
    bool? IncludeAudienceHidden = null);
