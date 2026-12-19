/*
 File: backend/src/Nabz.Infrastructure/V2/AuthenticationService.cs
 Description: Individual first factor, verified SMS challenge and opaque session issuance
 Parent Dependencies: Nabz.Application, Nabz.Domain
*/
using System.Text.RegularExpressions;
using Nabz.Application.Identity;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Infrastructure.V2;

public sealed class AuthenticationService(IAuthenticationRepository repository, IAccountAccessRepository accounts,
    ICommandRepository commands, IV2UnitOfWork uow, CommandExecution execution, TimeProvider clock,
    AuthenticationCrypto crypto, IOtpDelivery delivery) : IAuthenticationService
{
    private sealed record Prepared(LoginChallenge Challenge, string Mobile, string Code);

    public async Task<InvitationDto> InviteAsync(Actor actor, InviteAccountCommand command, CancellationToken ct)
    {
        if (!actor.Roles.Contains(Role.HospitalAdmin) ||
            !await accounts.HasActiveRoleAsync(actor.AccountId, Role.HospitalAdmin, clock.GetUtcNow(), ct))
            throw new AccessDeniedException();
        if (command.VerificationReference is null || !Regex.IsMatch(command.VerificationReference, @"\A[A-Za-z0-9_-]{6,80}\z"))
            throw new DomainRuleException("identity_verification_reference_required");
        string? code = null;
        var result = await execution.RunAsync(actor, command.CommandId, "invite_account", command, async token =>
        {
            var now = clock.GetUtcNow();
            if (!await accounts.HasActiveRoleAsync(actor.AccountId, Role.HospitalAdmin, now, token)) throw new AccessDeniedException();
            var account = await accounts.FindActiveAccountAsync(command.AccountId, token) ?? throw new ResourceNotFoundException();
            if (await accounts.HasActiveRoleAsync(account.Id, Role.ProductAdmin, now, token) ||
                await accounts.HasActiveRoleAsync(account.Id, Role.HospitalAdmin, now, token))
                throw new AccessDeniedException();
            var identity = await repository.FindByAccountIdAsync(account.Id, token) ?? throw new ResourceNotFoundException();
            if (!IranMobile.IsValid(identity.Person.Mobile)) throw new DomainRuleException("registered_mobile_invalid");
            var credential = await repository.FindCredentialAsync(account.Id, token);
            // دعوت جایگزین بازیابی رمز نیست؛ حساب فعال‌شده از این مسیر قابل تصاحب نیست.
            if (credential?.PasswordHash is not null) throw new ConflictException("account_already_activated");
            if (credential is null)
            {
                credential = new AccountCredential { AccountId = account.Id, CreatedAt = now };
                repository.AddCredential(credential);
            }
            code = AuthenticationCrypto.NewSecret();
            credential.ActivationHash = AuthenticationCrypto.HashSecret(code);
            credential.ActivationExpiresAt = now.AddHours(24);
            credential.Generation++;
            credential.FailedAttempts = 0;
            credential.LockedUntil = null;
            commands.AddAudit(new AuditEvent { ActorAccountId = actor.AccountId, Action = "individual_invitation_issued",
                Reason = $"account:{account.Id};verification:{command.VerificationReference}", CorrelationId = command.CommandId });
            // رسید فقط شناسه/انقضا دارد؛ کد فعال‌سازی هرگز در رسید فرمان ذخیره نمی‌شود.
            return new InvitationReceipt(account.PublicId, credential.ActivationExpiresAt.Value);
        }, ct);
        return new(result.Value.AccountId, result.Value.ExpiresAt, result.IsReplay ? null : code, result.IsReplay);
    }

    private void RequireConfigured()
    {
        if (!crypto.IsConfigured || !delivery.IsConfigured) throw new AuthenticationUnavailableException();
    }
    private static string NormalizeDigits(string? input)
    {
        if (input is null) return "";
        return new string(input.Trim().Select(c => c is >= '۰' and <= '۹' ? (char)('0' + c - '۰') :
            c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') : c).ToArray());
    }
    private static bool IsAsciiDigits(string input, int length) =>
        input.Length == length && input.All(c => c is >= '0' and <= '9');

    public async Task<StartLoginDto> StartAsync(StartLoginRequest request, CancellationToken ct)
    {
        RequireConfigured();
        var id = NormalizeDigits(request.NationalId);
        if (!IsAsciiDigits(id, 10) || !IranNationalId.IsValid(id) ||
            string.IsNullOrEmpty(request.Secret) || request.Secret.Length > 128 ||
            request.Mode is not (LoginMode.Password or LoginMode.Activation))
            throw new AuthenticationRejectedException();

        var prepared = await uow.ExecuteAsync<Prepared?>(async token =>
        {
            var now = clock.GetUtcNow();
            // هویت ابتدا با کد ملی مشخص می‌شود؛ موبایل هیچ‌گاه کلید جست‌وجوی حساب نیست.
            var identity = await repository.FindByNationalIdAsync(id, token);
            var credential = identity is null ? null : await repository.FindCredentialAsync(identity.Account.Id, token);
            var activation = request.Mode == LoginMode.Activation;
            var valid = activation
                ? AuthenticationCrypto.Equal(AuthenticationCrypto.HashSecret(request.Secret), credential?.ActivationHash)
                    && credential?.PasswordHash is null && credential?.ActivationExpiresAt > now
                : AuthenticationCrypto.VerifyPassword(request.Secret, credential?.PasswordSalt, credential?.PasswordHash);

            if (identity is null || credential is null || credential.LockedUntil > now) return null;
            if (credential.LockedUntil is not null) { credential.LockedUntil = null; credential.FailedAttempts = 0; }
            if (!valid)
            {
                if (++credential.FailedAttempts >= 5) credential.LockedUntil = now.AddMinutes(15);
                // نتیجه رد خارج از تراکنش اعلام می‌شود تا شمارنده مستقل از خطای HTTP ثبت شود.
                return null;
            }
            if (!IranMobile.IsValid(identity.Person.Mobile)) return null;
            var recent = await repository.RecentChallengesAsync(identity.Account.Id, now.AddHours(-1), token);
            if (recent.Count >= 5 || recent.Any(x => x.CreatedAt > now.AddSeconds(-60)))
                throw new AuthenticationLimitedException();
            credential.FailedAttempts = 0;
            foreach (var old in recent.Where(x => x.ConsumedAt is null)) old.ConsumedAt = now;
            var challenge = new LoginChallenge { AccountId = identity.Account.Id, CredentialGeneration = credential.Generation,
                IsActivation = activation, CreatedAt = now, ExpiresAt = now.AddMinutes(5) };
            var code = AuthenticationCrypto.NewOtp();
            challenge.CodeHash = crypto.OtpHash(challenge.PublicId, code);
            challenge.MobileHash = crypto.MobileHash(identity.Person.Mobile);
            repository.AddChallenge(challenge);
            return new Prepared(challenge, identity.Person.Mobile, code);
        }, ct);
        if (prepared is null) throw new AuthenticationRejectedException();

        // پیامک بیرون تراکنش ارسال می‌شود. بدون پذیرش gateway، چالش هرگز قابل مصرف نیست.
        var sent = await delivery.SendAsync(prepared.Mobile, prepared.Code, ct);
        var accepted = await uow.ExecuteAsync(async token =>
        {
            var now = clock.GetUtcNow();
            var challenge = await repository.FindChallengeAsync(prepared.Challenge.PublicId, token);
            if (challenge is null || challenge.ConsumedAt is not null || challenge.ExpiresAt <= now) return false;
            if (!sent) { challenge.ConsumedAt = now; return false; }
            challenge.DeliveredAt = now;
            return true;
        }, ct);
        if (!accepted) throw new AuthenticationUnavailableException();
        return new(prepared.Challenge.PublicId, prepared.Challenge.ExpiresAt);
    }

    public async Task<SessionDto> FinishAsync(FinishLoginRequest request, CancellationToken ct)
    {
        RequireConfigured();
        var code = NormalizeDigits(request.Code);
        if (request.ChallengeId == Guid.Empty || !IsAsciiDigits(code, 6)) throw new AuthenticationRejectedException();
        if (request.NewPassword is not null && !AuthenticationCrypto.IsValidPassword(request.NewPassword))
            throw new DomainRuleException("password_length_invalid");
        var result = await uow.ExecuteAsync<SessionDto?>(async token =>
        {
            var now = clock.GetUtcNow();
            var challenge = await repository.FindChallengeAsync(request.ChallengeId, token);
            if (challenge is null || challenge.ConsumedAt is not null || challenge.DeliveredAt is null ||
                challenge.ExpiresAt <= now || challenge.FailedAttempts >= 5) return null;
            var identity = await repository.FindByAccountIdAsync(challenge.AccountId, token);
            var credential = await repository.FindCredentialAsync(challenge.AccountId, token);
            if (identity is null || credential is null || credential.Generation != challenge.CredentialGeneration ||
                !AuthenticationCrypto.Equal(crypto.MobileHash(identity.Person.Mobile), challenge.MobileHash))
            { challenge.ConsumedAt = now; return null; }
            if (!AuthenticationCrypto.Equal(crypto.OtpHash(challenge.PublicId, code), challenge.CodeHash))
            {
                if (++challenge.FailedAttempts >= 5) challenge.ConsumedAt = now;
                return null;
            }
            if (challenge.IsActivation)
            {
                if (credential.PasswordHash is not null || credential.ActivationHash is null || credential.ActivationExpiresAt is null || credential.ActivationExpiresAt <= now ||
                    !AuthenticationCrypto.IsValidPassword(request.NewPassword)) return null;
                var (salt, hash) = AuthenticationCrypto.Password(request.NewPassword!);
                credential.PasswordSalt = salt; credential.PasswordHash = hash;
                credential.ActivationHash = null; credential.ActivationExpiresAt = null;
                credential.Generation++;
            }
            else if (request.NewPassword is not null || credential.PasswordHash is null) return null;

            // مصرف OTP و صدور نشست یک تراکنش‌اند؛ replay نمی‌تواند توکن دیگری ایجاد کند.
            challenge.ConsumedAt = now;
            credential.FailedAttempts = 0; credential.LockedUntil = null;
            var sessionToken = AuthenticationCrypto.NewSecret();
            var expiry = now.AddHours(8);
            repository.AddSession(new Session { AccountId = challenge.AccountId, CreatedAt = now, ExpiresAt = expiry,
                TokenHash = AuthenticationCrypto.HashSecret(sessionToken) });
            commands.AddAudit(new AuditEvent { ActorAccountId = challenge.AccountId, Action = "individual_session_issued",
                CorrelationId = challenge.PublicId });
            return new SessionDto(sessionToken, expiry);
        }, ct);
        return result ?? throw new AuthenticationRejectedException();
    }
}
