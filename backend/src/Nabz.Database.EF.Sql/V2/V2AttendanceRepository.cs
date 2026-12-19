/*
 File: backend/src/Nabz.Database.EF.Sql/V2/V2AttendanceRepository.cs
 Description: SQL attendance event queries and appointment-state updates
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using Microsoft.EntityFrameworkCore;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Database.EF.Sql.V2;

public sealed class V2AttendanceRepository(V2DbContext db) : IAttendanceRepository
{
    public Task<CareEpisode?> FindEpisodeAsync(Guid publicId, CancellationToken ct) =>
        db.Set<CareEpisode>().AsNoTracking().SingleOrDefaultAsync(x => x.PublicId == publicId, ct);
    public Task<Appointment?> FindAppointmentAsync(long id, CancellationToken ct) =>
        db.Set<Appointment>().SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<AttendanceEvent?> LatestAsync(long episodeId, CancellationToken ct) =>
        db.Set<AttendanceEvent>().AsNoTracking().Where(x => x.EpisodeId == episodeId)
            .OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id).FirstOrDefaultAsync(ct);
    public void AddAttendance(AttendanceEvent attendance) => db.Add(attendance);
}
