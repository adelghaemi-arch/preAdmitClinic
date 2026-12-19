/*
 File: backend/src/Nabz.Infrastructure/V2/AppointmentService.cs
 Description: Transactional reception booking and cancellation
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using System.Text.Json;
using Nabz.Application.V2;
using Nabz.Domain.V2;
namespace Nabz.Infrastructure.V2;

public sealed class AppointmentService(IAppointmentRepository repository, IAccountAccessRepository accounts,
    ICommandRepository commands, IV2UnitOfWork uow, CommandExecution execution, TimeProvider clock) : IAppointmentService
{
    private async Task RequireReceptionAsync(Actor actor, CancellationToken ct)
    {
        if (!actor.Roles.Contains(Role.Reception) ||
            !await accounts.HasActiveRoleAsync(actor.AccountId, Role.Reception, clock.GetUtcNow(), ct))
            throw new AccessDeniedException();
    }

    public async Task<CommandResult<AppointmentDto>> BookAsync(Actor actor, BookAppointmentCommand command, CancellationToken ct)
    {
        await RequireReceptionAsync(actor, ct);
        return await execution.RunAsync(actor, command.CommandId, "book_appointment", command, async token =>
        {
            await RequireReceptionAsync(actor, token);
            var episode = await repository.FindEpisodeAsync(command.EpisodeId, token) ?? throw new ResourceNotFoundException();
            if (episode.State == EpisodeState.Dispositioned) throw new DomainRuleException("episode_closed");
            if (command.ScheduledAt <= clock.GetUtcNow()) throw new DomainRuleException("appointment_must_be_future");
            var appointment = new Appointment { EpisodeId = episode.Id, ScheduledAt = command.ScheduledAt, State = AppointmentState.Booked };
            repository.Add(appointment);
            await uow.SaveAsync(token);
            commands.AddAudit(new AuditEvent { ActorAccountId = actor.AccountId, HealthRecordId = episode.HealthRecordId,
                Action = "appointment_booked", CorrelationId = command.CommandId });
            commands.AddOutbox(new OutboxMessage { Kind = "AppointmentBooked",
                PayloadJson = JsonSerializer.Serialize(new { AppointmentId = appointment.Id, EpisodeId = episode.Id }), Priority = 10 });
            return new AppointmentDto(appointment.Id, episode.PublicId, appointment.ScheduledAt, appointment.State);
        }, ct);
    }

    public async Task<CommandResult<AppointmentDto>> CancelAsync(Actor actor, CancelAppointmentCommand command, CancellationToken ct)
    {
        await RequireReceptionAsync(actor, ct);
        return await execution.RunAsync(actor, command.CommandId, "cancel_appointment", command, async token =>
        {
            await RequireReceptionAsync(actor, token);
            var reason = command.Reason?.Trim();
            if (string.IsNullOrEmpty(reason) || reason.Length > 500) throw new DomainRuleException("appointment_reason_invalid");
            var appointment = await repository.FindAppointmentAsync(command.AppointmentId, token) ?? throw new ResourceNotFoundException();
            var episode = await repository.FindEpisodeAsync(appointment.EpisodeId, token) ?? throw new ResourceNotFoundException();
            if (appointment.State != AppointmentState.Booked) throw new ConflictException("appointment_not_booked");
            // لغو نوبت وضعیت دوره یا حضور بیمار را تغییر نمی‌دهد.
            appointment.State = AppointmentState.Cancelled;
            appointment.DispositionReason = reason;
            commands.AddAudit(new AuditEvent { ActorAccountId = actor.AccountId, HealthRecordId = episode.HealthRecordId,
                Action = "appointment_cancelled", CorrelationId = command.CommandId });
            commands.AddOutbox(new OutboxMessage { Kind = "AppointmentCancelled",
                PayloadJson = JsonSerializer.Serialize(new { AppointmentId = appointment.Id, EpisodeId = episode.Id }), Priority = 10 });
            return new AppointmentDto(appointment.Id, episode.PublicId, appointment.ScheduledAt, appointment.State);
        }, ct);
    }
}
