/*
 File: backend/src/Nabz.Infrastructure/V2/AttendanceService.cs
 Description: Physical presence independent of bookings, processes and admissions
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using System.Text.Json;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Infrastructure.V2;

public sealed class AttendanceService(IAttendanceRepository repository, IAccountAccessRepository accounts,
    ICommandRepository commands, IV2UnitOfWork uow, CommandExecution execution, TimeProvider clock) : IAttendanceService
{
    private async Task RequireReceptionAsync(Actor actor, CancellationToken ct)
    {
        if (!actor.Roles.Contains(Role.Reception) ||
            !await accounts.HasActiveRoleAsync(actor.AccountId, Role.Reception, clock.GetUtcNow(), ct))
            throw new AccessDeniedException();
    }

    public async Task<CommandResult<AttendanceDto>> RecordAsync(Actor actor, RecordAttendanceCommand command, CancellationToken ct)
    {
        // حضور واقعی یک فرمان پذیرش است؛ مالک پرونده یا ادمین صرفاً با نقش خود حق ثبت آن را ندارند.
        await RequireReceptionAsync(actor, ct);
        return await execution.RunAsync(actor, command.CommandId, "record_attendance", command, async token =>
        {
            await RequireReceptionAsync(actor, token);
            var episode = await repository.FindEpisodeAsync(command.EpisodeId, token) ?? throw new ResourceNotFoundException();
            var latest = await repository.LatestAsync(episode.Id, token);
            var now = clock.GetUtcNow();
            long? appointmentId = null;
            if (command.IsExit)
            {
                if (latest is null || latest.IsExit) throw new ConflictException("no_open_attendance");
                if (command.AppointmentId is long requested && requested != latest.AppointmentId)
                    throw new DomainRuleException("exit_appointment_mismatch");
                appointmentId = latest.AppointmentId;
            }
            else
            {
                if (episode.State == EpisodeState.Dispositioned) throw new DomainRuleException("episode_closed");
                if (latest is { IsExit: false }) throw new ConflictException("attendance_already_open");
                if (command.AppointmentId is long requested)
                {
                    var appointment = await repository.FindAppointmentAsync(requested, token);
                    if (appointment is null || appointment.EpisodeId != episode.Id)
                        throw new DomainRuleException("appointment_not_in_episode");
                    if (appointment.State != AppointmentState.Booked)
                        throw new DomainRuleException("appointment_not_booked");
                    appointment.State = AppointmentState.Attended;
                    appointmentId = appointment.Id;
                }
            }

            // بدون نوبت نیز حضور واقعی ثبت می‌شود. هیچ نوبت، پذیرش داخلی یا نمونه فرایند مصنوعی ساخته نمی‌شود.
            var attendance = new AttendanceEvent { EpisodeId = episode.Id, AppointmentId = appointmentId,
                ActorAccountId = actor.AccountId, OccurredAt = now, IsExit = command.IsExit, CreatedAt = now };
            repository.AddAttendance(attendance);
            await uow.SaveAsync(token);
            commands.AddAudit(new AuditEvent { ActorAccountId = actor.AccountId, HealthRecordId = episode.HealthRecordId,
                Action = command.IsExit ? "attendance_exit" : "attendance_arrival", CorrelationId = command.CommandId });
            commands.AddOutbox(new OutboxMessage { Kind = command.IsExit ? "AttendanceExited" : "AttendanceArrived",
                PayloadJson = JsonSerializer.Serialize(new { AttendanceId = attendance.Id, EpisodeId = episode.Id }), Priority = 10 });
            return new AttendanceDto(attendance.Id, episode.PublicId, attendance.AppointmentId, attendance.OccurredAt, attendance.IsExit);
        }, ct);
    }
}
