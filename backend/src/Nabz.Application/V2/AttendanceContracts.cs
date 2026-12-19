/*
 File: backend/src/Nabz.Application/V2/AttendanceContracts.cs
 Description: Independent physical arrival and departure commands
 Parent Dependencies: Nabz.Domain
*/
using Nabz.Domain.V2;

namespace Nabz.Application.V2;

public sealed record RecordAttendanceCommand(Guid CommandId, Guid EpisodeId, long? AppointmentId, bool IsExit);
public sealed record AttendanceDto(long AttendanceId, Guid EpisodeId, long? AppointmentId, DateTimeOffset OccurredAt, bool IsExit);
public interface IAttendanceService
{
    Task<CommandResult<AttendanceDto>> RecordAsync(Actor actor, RecordAttendanceCommand command, CancellationToken ct);
}
public interface IAttendanceRepository
{
    Task<CareEpisode?> FindEpisodeAsync(Guid publicId, CancellationToken ct);
    Task<Appointment?> FindAppointmentAsync(long id, CancellationToken ct);
    Task<AttendanceEvent?> LatestAsync(long episodeId, CancellationToken ct);
    void AddAttendance(AttendanceEvent attendance);
}
