/*
 File: backend/src/Nabz.Api/Controllers/ClinicalFormsController.cs
 Description: API فرم بالینی — کانال، package، fork، visit، صف، hydrate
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

    /// <summary>UC-ADM-27 — طراحی فقط Admin/Platform؛ پزشک دیگر فرم نمی‌سازد.</summary>
    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("definitions")]
    public async Task<IActionResult> UpsertDefinition([FromQuery] Guid clinicId, [FromBody] ClinicalUpsertBody body, CancellationToken ct)
        => Ok(await clinical.UpsertDefinitionAsync(
            clinicId, User.GetUserId(), asClinicAdmin: true,
            body.FormId, body.Code, body.Title, body.WarningText, body.TargetAudienceJson ?? "{}",
            body.SortOrder, body.SpecialtyTagsJson, ct));

    [Authorize(Roles = "Admin,Platform")]
    [HttpPut("definitions/{id:guid}/structure")]
    public async Task<IActionResult> UpsertStructure(Guid id, [FromBody] ClinicalStructureBody body, CancellationToken ct)
    {
        await clinical.UpsertStructureAsync(id, User.GetUserId(), asClinicAdmin: true, body.Sections, body.Items, ct);
        return Ok(new { ok = true });
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpGet("package")]
    public async Task<IActionResult> ExportPackage([FromQuery] Guid clinicId, CancellationToken ct)
        => Ok(await clinical.ExportPackageAsync(clinicId, ct));

    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("package")]
    public async Task<IActionResult> ImportPackage([FromQuery] Guid clinicId, [FromBody] FormPackageDto body, CancellationToken ct)
        => Ok(await clinical.ImportPackageAsync(clinicId, body, ct));

    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("definitions/{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, [FromQuery] bool setActive = true, CancellationToken ct = default)
    {
        await clinical.PublishAsync(id, User.GetUserId(), asClinicAdmin: true, setActive, ct);
        return Ok(new { ok = true });
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("definitions/{id:guid}/fork")]
    public async Task<IActionResult> Fork(Guid id, CancellationToken ct)
        => Ok(await clinical.ForkFormAsync(id, User.GetUserId(), asClinicAdmin: true, ct));

    [Authorize(Roles = "Admin,Platform")]
    [HttpPut("channels/{code}")]
    public async Task<IActionResult> SetChannel(
        string code, [FromQuery] Guid clinicId, [FromBody] FormSetChannelBody body, CancellationToken ct)
    {
        await clinical.SetChannelAsync(clinicId, code, body.ActiveFormId, body.PreviewFormId, ct);
        return Ok(new { ok = true });
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpGet("channels/{code}")]
    public async Task<IActionResult> GetChannel(string code, [FromQuery] Guid clinicId, CancellationToken ct)
    {
        var ch = await clinical.GetChannelAsync(clinicId, code, ct);
        return ch is null ? NotFound() : Ok(ch);
    }

    [Authorize(Roles = "Admin,Platform")]
    [HttpPost("definitions/{id:guid}/structure-from-json")]
    public async Task<IActionResult> StructureFromJson(Guid id, [FromBody] FormPackageFormDto body, CancellationToken ct)
    {
        await clinical.ApplyStructureFromPackageFormAsync(id, User.GetUserId(), asClinicAdmin: true, body, ct);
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

    /// <summary>UC-SPC-23 — اتصال/قطع HisReception به جلسهٔ باز.</summary>
    [Authorize(Roles = "Specialist")]
    [HttpPut("visits/{id:guid}/his-reception")]
    public async Task<IActionResult> AttachHisReception(Guid id, [FromBody] AttachHisReceptionBody body, CancellationToken ct)
    {
        try
        {
            return Ok(await clinical.AttachHisReceptionAsync(
                id, body.ExternalHisReceptionId, body.HisInsuranceExternalId, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [Authorize(Roles = "Specialist")]
    [HttpGet("patients/{patientId:guid}/form-queue")]
    public async Task<IActionResult> FormQueue(
        Guid patientId, [FromQuery] Guid clinicId, [FromQuery] Guid visitId, CancellationToken ct)
        => Ok(await clinical.GetFormQueueAsync(clinicId, patientId, User.GetUserId(), visitId, ct));

    [Authorize(Roles = "Specialist")]
    [HttpPost("responses")]
    public async Task<IActionResult> SaveResponse([FromBody] ClinicalSaveResponseBody body, CancellationToken ct)
    {
        try
        {
            var status = string.Equals(body.Status, "Submitted", StringComparison.OrdinalIgnoreCase)
                ? FormResponseStatus.Submitted
                : FormResponseStatus.Draft;
            return Ok(await clinical.SaveResponseAsync(
                body.PatientId, body.FormId, body.VisitId, User.GetUserId(),
                status, body.Answers ?? [], body.IncludeAudienceHidden, ct));
        }
        catch (InvalidOperationException ex)
        {
            // فیلد اجباری خالی و غیره — 400 با پیام فارسی، نه 500 مبهم
            return BadRequest(new { error = ex.Message });
        }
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

public sealed record AttachHisReceptionBody(string? ExternalHisReceptionId, string? HisInsuranceExternalId = null);

public sealed record ClinicalSaveResponseBody(
    Guid PatientId, Guid FormId, Guid VisitId, string Status, List<FormAnswerInput>? Answers,
    bool? IncludeAudienceHidden = null);

public sealed record FormSetChannelBody(Guid? ActiveFormId, Guid? PreviewFormId);
