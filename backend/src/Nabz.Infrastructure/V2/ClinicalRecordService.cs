/*
 File: backend/src/Nabz.Infrastructure/V2/ClinicalRecordService.cs
 Description: Independent measurements and append-only correction versions
 Parent Dependencies: Nabz.Infrastructure, Nabz.Application, Nabz.Domain
 */
using System.Text.Json;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Infrastructure.V2;

public sealed class ClinicalRecordService(ICareRepository care, IAccessService access, ICommandRepository commands, IV2UnitOfWork uow, CommandExecution execution, TimeProvider clock) : IClinicalRecordService
{
    public async Task<CommandResult<ObservationDto>> RecordAsync(Actor actor, ObservationCommand command, CancellationToken ct)
    {
        if (!actor.Roles.Contains(Role.Clinician)) throw new AccessDeniedException();
        if (command.State is not (EntryState.Draft or EntryState.Verified)) throw new DomainRuleException("invalid_entry_state");
        var record = await care.FindRecordAsync(command.RecordId, ct) ?? throw new ResourceNotFoundException();
        await access.RequireRecordAsync(actor, record.Id, RecordScope.Clinical, ct);
        return await execution.RunAsync(actor, command.CommandId, "record_observation", command, async token =>
        {
            await access.RequireRecordAsync(actor, record.Id, RecordScope.Clinical, token);
            if (!await care.ConceptExistsAsync(command.ConceptId, token)) throw new DomainRuleException("concept_not_found");
            long? episodeId = null;
            if (command.EpisodeId is Guid epId)
            {
                var episode = await care.FindEpisodeAsync(epId, token) ?? throw new ResourceNotFoundException();
                if (episode.HealthRecordId != record.Id) throw new AccessDeniedException();
                episodeId = episode.Id;
            }
            var entry = new RecordEntry { HealthRecordId = record.Id, EpisodeId = episodeId }; care.AddEntry(entry); await uow.SaveAsync(token);
            var observation = new Observation { RecordEntryId = entry.Id, ConceptId = command.ConceptId }; care.AddObservation(observation);
            var version = new EntryVersion { RecordEntryId = entry.Id, Revision = 1, State = command.State, RawValue = command.RawValue, NumericValue = command.NumericValue, ValueCode = command.ValueCode, Unit = command.Unit, Method = command.Method, Specimen = command.Specimen, OccurredAt = command.OccurredAt, RecordedAt = clock.GetUtcNow(), VerifiedAt = command.State == EntryState.Verified ? clock.GetUtcNow() : null, Source = "clinician", ActorAccountId = actor.AccountId };
            care.AddEntryVersion(version);
            await uow.SaveAsync(token);
            AuditAndNotify(actor, record.Id, command.CommandId, version, "observation_recorded");
            return new ObservationDto(observation.Id, version.Id, version.Revision, version.State);
        }, ct);
    }

    public async Task<CommandResult<ObservationDto>> CorrectAsync(Actor actor, CorrectObservationCommand command, CancellationToken ct)
    {
        if (!actor.Roles.Contains(Role.Clinician)) throw new AccessDeniedException();
        var observation = await care.FindObservationAsync(command.ObservationId, ct) ?? throw new ResourceNotFoundException();
        var entry = await care.FindEntryAsync(observation.RecordEntryId, ct) ?? throw new ResourceNotFoundException();
        await access.RequireRecordAsync(actor, entry.HealthRecordId, RecordScope.Clinical, ct);
        return await execution.RunAsync(actor, command.CommandId, "correct_observation", command, async token =>
        {
            await access.RequireRecordAsync(actor, entry.HealthRecordId, RecordScope.Clinical, token);
            var prior = await care.GetLatestEntryVersionAsync(entry.Id, token) ?? throw new ResourceNotFoundException();
            if (prior.Id != command.ExpectedLatestVersionId) throw new ConflictException("entry_version_conflict");
            if (string.IsNullOrWhiteSpace(command.Reason)) throw new DomainRuleException("correction_reason_required");
            // نسخه معتبر قبلی درجا بازنویسی نمی‌شود؛ اندازه‌گیری مستقل هم فرمان دیگری دارد.
            if (prior.State == EntryState.Verified && command.RawValue is null && command.NumericValue is null && command.ValueCode is null)
                throw new DomainRuleException("unknown_cannot_replace_verified");
            var next = new EntryVersion { RecordEntryId = entry.Id, Revision = prior.Revision + 1, State = EntryState.Verified, RawValue = command.RawValue, NumericValue = command.NumericValue, ValueCode = command.ValueCode, Unit = command.Unit, Method = command.Method, Specimen = command.Specimen, OccurredAt = command.OccurredAt, RecordedAt = clock.GetUtcNow(), VerifiedAt = clock.GetUtcNow(), Source = "clinician_correction", ActorAccountId = actor.AccountId };
            care.AddEntryVersion(next);
            care.AddEntryDecision(new() { EntryVersionId = prior.Id, ActorAccountId = actor.AccountId, Decision = "Superseded", Reason = command.Reason });
            await uow.SaveAsync(token);
            AuditAndNotify(actor, entry.HealthRecordId, command.CommandId, next, "observation_corrected");
            return new ObservationDto(observation.Id, next.Id, next.Revision, next.State);
        }, ct);
    }

    private void AuditAndNotify(Actor actor, long recordId, Guid correlation, EntryVersion version, string action)
    {
        commands.AddAudit(new() { ActorAccountId = actor.AccountId, HealthRecordId = recordId, CorrelationId = correlation, Action = action });
        if (version.State == EntryState.Verified) commands.AddOutbox(new() { Kind = action, PayloadJson = JsonSerializer.Serialize(new { version.Id }), Priority = 10 });
    }
}
