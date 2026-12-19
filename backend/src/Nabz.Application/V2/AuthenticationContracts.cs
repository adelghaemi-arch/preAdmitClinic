/*
 File: backend/src/Nabz.Application/V2/AuthenticationContracts.cs
 Description: Individual sign-in, invitation and verified SMS challenge ports
 Parent Dependencies: Nabz.Domain
*/
using Nabz.Domain.V2;

namespace Nabz.Application.V2;

public enum LoginMode { Password, Activation }
public sealed record InviteAccountCommand(Guid CommandId, Guid AccountId, string VerificationReference);
public sealed record InvitationReceipt(Guid AccountId, DateTimeOffset ExpiresAt);
public sealed record InvitationDto(Guid AccountId, DateTimeOffset ExpiresAt, string? ActivationCode, bool IsReplay);
public sealed record StartLoginRequest(string NationalId, string Secret, LoginMode Mode);
public sealed record StartLoginDto(Guid ChallengeId, DateTimeOffset ExpiresAt);
public sealed record FinishLoginRequest(Guid ChallengeId, string Code, string? NewPassword);
public sealed record SessionDto(string Token, DateTimeOffset ExpiresAt);
public sealed record LoginIdentity(Account Account, Person Person);

public interface IAuthenticationService
{
    Task<InvitationDto> InviteAsync(Actor actor, InviteAccountCommand command, CancellationToken ct);
    Task<StartLoginDto> StartAsync(StartLoginRequest request, CancellationToken ct);
    Task<SessionDto> FinishAsync(FinishLoginRequest request, CancellationToken ct);
}

public interface IAuthenticationRepository
{
    Task<LoginIdentity?> FindByNationalIdAsync(string id, CancellationToken ct);
    Task<LoginIdentity?> FindByAccountIdAsync(long id, CancellationToken ct);
    Task<AccountCredential?> FindCredentialAsync(long accountId, CancellationToken ct);
    Task<LoginChallenge?> FindChallengeAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<LoginChallenge>> RecentChallengesAsync(long accountId, DateTimeOffset since, CancellationToken ct);
    void AddCredential(AccountCredential credential);
    void AddChallenge(LoginChallenge challenge);
    void AddSession(Session session);
}

public interface IOtpDelivery
{
    bool IsConfigured { get; }
    Task<bool> SendAsync(string registeredMobile, string code, CancellationToken ct);
}

public sealed class AuthenticationRejectedException : Exception { public AuthenticationRejectedException() : base("authentication_rejected") { } }
public sealed class AuthenticationLimitedException : Exception { public AuthenticationLimitedException() : base("authentication_limited") { } }
public sealed class AuthenticationUnavailableException : Exception { public AuthenticationUnavailableException() : base("authentication_unavailable") { } }
