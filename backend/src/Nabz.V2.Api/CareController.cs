/*
 File: backend/src/Nabz.V2.Api/CareController.cs
 Description: Authenticated DTO endpoints for initial V2 vertical slices
 Parent Dependencies: Nabz.Application
*/
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nabz.Application.V2;

[ApiController, Authorize, Route("api/v1")]
public sealed class CareController(IIdentityCareService identity, IWorkflowService workflow, IClinicalRecordService clinical, IRecordSelectionService selection) : ControllerBase
{
    private Actor Current => (Actor)HttpContext.Items[SessionAuthenticationHandler.ActorKey]!;
    [HttpGet("session")]
    public IActionResult Session() => Ok(new { roles = Current.Roles });
    [HttpGet("session/subjects")]
    public Task<SelectableRecordPage> Subjects([FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default) =>
        selection.ListAsync(Current, page, pageSize, ct);
    [HttpGet("session/subjects/{recordId:guid}")]
    public Task<SelectableRecordDto> SelectSubject(Guid recordId, CancellationToken ct) => selection.SelectAsync(Current, recordId, ct);
    [HttpGet("records/{recordId:guid}")]
    public Task<RecordDto> Record(Guid recordId, CancellationToken ct) => identity.GetRecordAsync(Current, recordId, ct);
    [HttpPost("contracts/{contractId:long}/members/import")]
    public Task<IReadOnlyList<ImportRowResult>> Import(long contractId, [FromBody] ImportRow[] rows, CancellationToken ct) => identity.ImportMembersAsync(Current, contractId, rows, ct);
    [HttpPost("processes")]
    public Task<CommandResult<ProcessDto>> Start([FromBody] StartProcessCommand command, CancellationToken ct) => workflow.StartAsync(Current, command, ct);
    [HttpPost("observations")]
    public Task<CommandResult<ObservationDto>> Observe([FromBody] ObservationCommand command, CancellationToken ct) => clinical.RecordAsync(Current, command, ct);
    [HttpPost("observations/corrections")]
    public Task<CommandResult<ObservationDto>> Correct([FromBody] CorrectObservationCommand command, CancellationToken ct) => clinical.CorrectAsync(Current, command, ct);
}
