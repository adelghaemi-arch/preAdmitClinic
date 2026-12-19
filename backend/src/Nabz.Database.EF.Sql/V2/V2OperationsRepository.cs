/*
 File: backend/src/Nabz.Database.EF.Sql/V2/V2OperationsRepository.cs
 Description: SQL persistence for internal admission and process disposition
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using Microsoft.EntityFrameworkCore;
using Nabz.Application.V2;
using Nabz.Domain.V2;
namespace Nabz.Database.EF.Sql.V2;
public sealed class V2OperationsRepository(V2DbContext db) : IOperationsRepository
{
    public Task<CareEpisode?> FindEpisodeAsync(Guid id, CancellationToken ct) =>
        db.Set<CareEpisode>().AsNoTracking().SingleOrDefaultAsync(x => x.PublicId == id, ct);
    public Task<CareEpisode?> FindEpisodeAsync(long id, CancellationToken ct) =>
        db.Set<CareEpisode>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<ProcessInstance?> FindProcessAsync(Guid id, CancellationToken ct) =>
        db.Set<ProcessInstance>().SingleOrDefaultAsync(x => x.PublicId == id, ct);
    public Task<bool> HasActiveChildrenAsync(long id, CancellationToken ct) =>
        db.Set<ProcessInstance>().AnyAsync(x => x.ParentId == id && x.IsActive, ct);
    public Task<bool> HasActiveAttemptsAsync(long id, CancellationToken ct) =>
        db.Set<StepAttempt>().AnyAsync(x => x.ProcessInstanceId == id && x.IsActive, ct);
    public void AddAdmission(InternalAdmission admission) => db.Add(admission);
    public void AddWorkflowEvent(WorkflowEvent item) => db.Add(item);
}
