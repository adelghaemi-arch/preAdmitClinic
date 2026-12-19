/*
 File: backend/src/Nabz.Infrastructure/V2/BootstrapService.cs
 Description: Explicit installation-only provisioning without defaults or sample data
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using System.Text.RegularExpressions;
using Nabz.Application.Identity;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Infrastructure.V2;

public sealed class BootstrapService(IBootstrapRepository repository, ICommandRepository commands,
    IV2UnitOfWork uow, TimeProvider clock) : IBootstrapService
{
    public Task<BootstrapResult> InitializeAsync(BootstrapCommand command, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(command.HospitalName) || command.HospitalName.Trim().Length > 400)
            throw new DomainRuleException("hospital_name_invalid");
        var people = new[]
        {
            (Role.ProductAdmin, command.ProductAdministrator),
            (Role.HospitalAdmin, command.HospitalAdministrator),
            (Role.Clinician, command.FallbackPhysician)
        };
        // حساب‌های ممتاز پلتفرم و بیمارستان در نصب اولیه از هم جدا هستند؛ موبایل مشترک مانعی ندارد.
        if (people.Select(x => x.Item2.NationalId).Distinct(StringComparer.Ordinal).Count() != 3 ||
            people.Any(x => !Valid(x.Item2)))
            throw new DomainRuleException("verified_distinct_bootstrap_identities_required");

        return uow.ExecuteAsync(async token =>
        {
            if (!await repository.IsInitialIdentityStateEmptyAsync(token))
                throw new ConflictException("bootstrap_already_initialized");
            var now = clock.GetUtcNow();
            var issued = new List<BootstrapInvitation>();
            long fallbackId = 0;
            foreach (var (role, data) in people)
            {
                var person = new Person { NationalId = data.NationalId, FirstName = data.FirstName.Trim(),
                    LastName = data.LastName.Trim(), Mobile = data.Mobile, CreatedAt = now };
                repository.AddPerson(person);
                await uow.SaveAsync(token);
                repository.AddRecord(new HealthRecord { PersonId = person.Id, CreatedAt = now });
                var account = new Account { PersonId = person.Id, CreatedAt = now };
                repository.AddAccount(account);
                await uow.SaveAsync(token);
                repository.AddRole(new RoleAssignment { AccountId = account.Id, Role = role, CreatedAt = now });
                var code = AuthenticationCrypto.NewSecret();
                var expiry = now.AddHours(24);
                repository.AddCredential(new AccountCredential { AccountId = account.Id, ActivationHash = AuthenticationCrypto.HashSecret(code),
                    ActivationExpiresAt = expiry, Generation = 1, CreatedAt = now });
                commands.AddAudit(new AuditEvent { ActorAccountId = account.Id, Action = "installation_identity_bootstrapped",
                    Reason = $"role:{role};operator_verification:{data.VerificationReference}", CorrelationId = Guid.NewGuid(), CreatedAt = now });
                issued.Add(new(role, account.PublicId, code, expiry));
                if (role == Role.Clinician) fallbackId = account.Id;
            }
            repository.AddHospitalProfile(new HospitalProfile { Name = command.HospitalName.Trim(), FallbackPhysicianAccountId = fallbackId,
                TimeZoneId = "Asia/Tehran", CreatedAt = now });
            // کدها فقط بعد از commit به اپراتور واقعی تحویل داده می‌شوند؛ هیچ seed یا رمز ثابتی وجود ندارد.
            return new BootstrapResult(issued);
        }, ct);
    }

    private static bool Valid(VerifiedBootstrapPerson p) =>
        p.NationalId is { Length: 10 } && p.NationalId.All(c => c is >= '0' and <= '9') &&
        IranNationalId.IsValid(p.NationalId) && IranMobile.IsValid(p.Mobile) &&
        !string.IsNullOrWhiteSpace(p.FirstName) && p.FirstName.Trim().Length <= 400 &&
        !string.IsNullOrWhiteSpace(p.LastName) && p.LastName.Trim().Length <= 400 &&
        p.VerificationReference is not null && Regex.IsMatch(p.VerificationReference, @"\A[A-Za-z0-9_-]{6,80}\z");
}
