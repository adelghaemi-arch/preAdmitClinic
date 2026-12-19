/*
 File: backend/src/Nabz.Database.EF.Sql/V2/V2AppointmentRepository.cs
 Description: SQL persistence for episode appointments
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using Microsoft.EntityFrameworkCore;
using Nabz.Application.V2;
using Nabz.Domain.V2;
namespace Nabz.Database.EF.Sql.V2;

public sealed class V2AppointmentRepository(V2DbContext db) : IAppointmentRepository
{
    public Task<CareEpisode?> FindEpisodeAsync(Guid id, CancellationToken ct) =>
        db.Set<CareEpisode>().AsNoTracking().SingleOrDefaultAsync(x => x.PublicId == id, ct);
    public Task<CareEpisode?> FindEpisodeAsync(long id, CancellationToken ct) =>
        db.Set<CareEpisode>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<Appointment?> FindAppointmentAsync(long id, CancellationToken ct) =>
        db.Set<Appointment>().SingleOrDefaultAsync(x => x.Id == id, ct);
    public void Add(Appointment appointment) => db.Add(appointment);
}
