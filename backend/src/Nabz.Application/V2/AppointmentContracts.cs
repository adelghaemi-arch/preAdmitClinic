/*
 File: backend/src/Nabz.Application/V2/AppointmentContracts.cs
 Description: Reception booking and cancellation commands
 Parent Dependencies: Nabz.Domain
*/
using Nabz.Domain.V2;
namespace Nabz.Application.V2;

public sealed record BookAppointmentCommand(Guid CommandId, Guid EpisodeId, DateTimeOffset ScheduledAt);
public sealed record CancelAppointmentCommand(Guid CommandId, long AppointmentId, string Reason);
public sealed record AppointmentDto(long AppointmentId, Guid EpisodeId, DateTimeOffset ScheduledAt, AppointmentState State);
public interface IAppointmentService
{
    Task<CommandResult<AppointmentDto>> BookAsync(Actor actor, BookAppointmentCommand command, CancellationToken ct);
    Task<CommandResult<AppointmentDto>> CancelAsync(Actor actor, CancelAppointmentCommand command, CancellationToken ct);
}
public interface IAppointmentRepository
{
    Task<CareEpisode?> FindEpisodeAsync(Guid publicId, CancellationToken ct);
    Task<CareEpisode?> FindEpisodeAsync(long id, CancellationToken ct);
    Task<Appointment?> FindAppointmentAsync(long id, CancellationToken ct);
    void Add(Appointment appointment);
}
