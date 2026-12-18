/*
 File: backend/src/Nabz.Infrastructure/V2/IdentityCareService.cs
 Description: Roster imports with per-row transactions and independent care episodes
 Parent Dependencies: Nabz.Infrastructure, Nabz.Application, Nabz.Domain
 */
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Nabz.Application.Identity;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Infrastructure.V2;

public sealed class IdentityCareService(ICareRepository care, ICommandRepository commands, IAccessService access, IV2UnitOfWork uow, TimeProvider clock) : IIdentityCareService
{
    public async Task<RecordDto> GetRecordAsync(Actor actor, Guid publicRecordId, CancellationToken ct)
    {
        var record = await care.FindRecordAsync(publicRecordId, ct) ?? throw new ResourceNotFoundException();
        await access.RequireRecordAsync(actor, record.Id, RecordScope.Profile, ct);
        var person = await care.GetPersonAsync(record.PersonId, ct) ?? throw new ResourceNotFoundException();
        return new(record.PublicId, person.PublicId, person.FirstName, person.LastName);
    }

    public async Task<IReadOnlyList<ImportRowResult>> ImportMembersAsync(Actor actor, long contractId, IReadOnlyList<ImportRow> rows, CancellationToken ct)
    {
        if (!actor.Roles.Contains(Role.HospitalAdmin)) throw new AccessDeniedException();
        if (rows.Count is < 1 or > 1000) throw new DomainRuleException("invalid_import_size");
        var results = new List<ImportRowResult>(rows.Count);
        for (var index = 0; index < rows.Count; index++)
        {
            ct.ThrowIfCancellationRequested();
            var rowNumber = index + 1;
            var raw = rows[index];
            var nationalId = DigitNormalizer.DigitsOnly(raw.NationalId);
            var mobile = IranMobile.Normalize(raw.Mobile);
            if (nationalId.Length != 10 || !IranNationalId.IsValid(nationalId) || !IranMobile.IsValid(mobile)
                || string.IsNullOrWhiteSpace(raw.FirstName) || string.IsNullOrWhiteSpace(raw.LastName) || raw.FirstName.Length > 400 || raw.LastName.Length > 400 || raw.PersonnelCode?.Length > 400 || raw.Gender?.Length > 400)
            { results.Add(new(rowNumber, "Rejected", "identity_validation", null, null)); continue; }
            DateOnly? birthDate = null;
            if (!string.IsNullOrWhiteSpace(raw.BirthDate))
            {
                if (!DateOnly.TryParseExact(raw.BirthDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                { results.Add(new(rowNumber, "Rejected", "invalid_birth_date", null, null)); continue; }
                birthDate = parsed;
            }
            try
            {
                // خطای یک ردیف نباید تراکنش ردیف های معتبر دیگر را برگرداند.
                results.Add(await uow.ExecuteAsync(async token =>
                {
                    var contract = await care.GetContractAsync(contractId, token) ?? throw new ResourceNotFoundException();
                    if (!contract.IsActive) throw new DomainRuleException("contract_inactive");
                    var person = await care.FindPersonAsync(nationalId, token);
                    if (person is not null)
                    {
                        if (person.MergedIntoPersonId.HasValue) throw new DomainRuleException("identity_requires_review");
                        var same = string.Equals(person.FirstName.Trim(), raw.FirstName.Trim(), StringComparison.Ordinal)
                            && string.Equals(person.LastName.Trim(), raw.LastName.Trim(), StringComparison.Ordinal)
                            && string.Equals(person.Mobile, mobile, StringComparison.Ordinal)
                            && (!birthDate.HasValue || !person.BirthDate.HasValue || person.BirthDate == birthDate)
                            && (string.IsNullOrWhiteSpace(raw.Gender) || string.IsNullOrWhiteSpace(person.Gender) || person.Gender == raw.Gender);
                        if (!same)
                        {
                            // تعارض را ثبت می‌کنیم ولی اطلاعات موجود حتی برای عضویت جدید بازنویسی نمی‌شود.
                            var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{nationalId}|{mobile}|{raw.FirstName}|{raw.LastName}|{raw.BirthDate}|{raw.Gender}")));
                            care.AddDuplicateCase(new() { ExistingPersonId = person.Id, CandidateFingerprint = fingerprint, Reason = "roster_identity_conflict" });
                            commands.AddAudit(new() { ActorAccountId = actor.AccountId, Action = "identity_conflict_review_required", CorrelationId = Guid.NewGuid() });
                            await uow.SaveAsync(token);
                            return new ImportRowResult(rowNumber, "Conflict", "identity_requires_review", null, null);
                        }
                        var membership = await care.FindMembershipAsync(contractId, person.Id, token);
                        if (membership is not null)
                        {
                            var existingRecord = await care.FindRecordByPersonAsync(person.Id, token);
                            var existingEpisode = await care.FindMembershipEpisodeAsync(membership.Id, token);
                            return new(rowNumber, "Duplicate", null, existingRecord?.PublicId, existingEpisode?.PublicId);
                        }
                    }
                    else
                    {
                        person = new() { NationalId = nationalId, Mobile = mobile, FirstName = raw.FirstName.Trim(), LastName = raw.LastName.Trim(), BirthDate = birthDate, Gender = raw.Gender };
                        care.AddPerson(person);
                        await uow.SaveAsync(token);
                    }
                    var record = await care.FindRecordByPersonAsync(person.Id, token);
                    if (record is null) { record = new() { PersonId = person.Id }; care.AddRecord(record); await uow.SaveAsync(token); }
                    var physician = contract.DefaultPhysicianAccountId;
                    if (physician is null || !await care.IsActivePhysicianAsync(physician.Value, clock.GetUtcNow(), token)) physician = await care.GetFallbackPhysicianAsync(token);
                    if (physician is null || !await care.IsActivePhysicianAsync(physician.Value, clock.GetUtcNow(), token)) throw new DomainRuleException("responsible_physician_required");
                    var enrollment = new ContractMember { ContractId = contract.Id, PersonId = person.Id, PersonnelCode = raw.PersonnelCode, PathwayVersionId = contract.DefaultPathwayVersionId };
                    care.AddMember(enrollment); await uow.SaveAsync(token);
                    var episode = new CareEpisode { HealthRecordId = record.Id, ContractMemberId = enrollment.Id, PathwayVersionId = enrollment.PathwayVersionId, ResponsibleAccountId = physician.Value };
                    care.AddEpisode(episode);
                    commands.AddAudit(new() { ActorAccountId = actor.AccountId, HealthRecordId = record.Id, Action = "membership_created", CorrelationId = Guid.NewGuid() });
                    await uow.SaveAsync(token);
                    return new(rowNumber, "Imported", null, record.PublicId, episode.PublicId);
                }, ct));
            }
            catch (DomainRuleException ex) { results.Add(new(rowNumber, "Rejected", ex.Code, null, null)); }
            catch (ConflictException ex) { results.Add(new(rowNumber, "Conflict", ex.Code, null, null)); }
        }
        return results;
    }
}
