/*
 File: backend/src/Nabz.Infrastructure/V2/RecordSelectionService.cs
 Description: Authoritative paged selection of own/consented health records
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Infrastructure.V2;

public sealed class RecordSelectionService(IRecordSelectionRepository repository, TimeProvider clock) : IRecordSelectionService
{
    public async Task<SelectableRecordDto> SelectAsync(Actor actor, Guid recordId, CancellationToken ct)
    {
        if (!actor.Roles.Contains(Role.Owner) && !actor.Roles.Contains(Role.Companion)) throw new AccessDeniedException();
        return await repository.FindAuthorizedAsync(actor, recordId, clock.GetUtcNow(), ct) ?? throw new AccessDeniedException();
    }

    public Task<SelectableRecordPage> ListAsync(Actor actor, int page, int pageSize, CancellationToken ct)
    {
        if (page is < 1 or > 10000 || pageSize is < 1 or > 50) throw new DomainRuleException("invalid_page");
        // کارتابل درمانی/پذیرش مسیر مستقل دارد؛ انتخاب موضوع فقط برای مالک و همراه است.
        if (!actor.Roles.Contains(Role.Owner) && !actor.Roles.Contains(Role.Companion))
            return Task.FromResult(new SelectableRecordPage([], page, false));
        return repository.ListAuthorizedAsync(actor, page, pageSize, clock.GetUtcNow(), ct);
    }
}
