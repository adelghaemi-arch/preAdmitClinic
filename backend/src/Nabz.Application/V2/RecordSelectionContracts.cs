/*
 File: backend/src/Nabz.Application/V2/RecordSelectionContracts.cs
 Description: Authorized subject selection detached from episode creation and shared mobile
 Parent Dependencies: Nabz.Domain
*/
namespace Nabz.Application.V2;

public sealed record SelectableRecordDto(Guid RecordId, bool IsSelf, bool CanViewProfile, string? FirstName, string? LastName);
public sealed record SelectableRecordPage(IReadOnlyList<SelectableRecordDto> Items, int Page, bool HasNext);

public interface IRecordSelectionRepository
{
    Task<SelectableRecordDto?> FindAuthorizedAsync(Actor actor, Guid recordId, DateTimeOffset now, CancellationToken ct);
    Task<SelectableRecordPage> ListAuthorizedAsync(Actor actor, int page, int pageSize, DateTimeOffset now, CancellationToken ct);
}
public interface IRecordSelectionService
{
    Task<SelectableRecordDto> SelectAsync(Actor actor, Guid recordId, CancellationToken ct);
    Task<SelectableRecordPage> ListAsync(Actor actor, int page, int pageSize, CancellationToken ct);
}
