/*
 File: backend/src/Nabz.Domain/V2/Authentication.cs
 Description: Individual credentials and one-time SMS login challenges
 Parent Dependencies: Nabz.Domain
*/
namespace Nabz.Domain.V2;

public sealed class AccountCredential : Entity
{
    public long AccountId { get; set; }
    public string? PasswordSalt { get; set; }
    public string? PasswordHash { get; set; }
    public string? ActivationHash { get; set; }
    public DateTimeOffset? ActivationExpiresAt { get; set; }
    public int Generation { get; set; }
    public int FailedAttempts { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public byte[] Version { get; set; } = [];
}

public sealed class LoginChallenge : Entity
{
    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long AccountId { get; set; }
    public int CredentialGeneration { get; set; }
    public bool IsActivation { get; set; }
    public string CodeHash { get; set; } = "";
    public string MobileHash { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public int FailedAttempts { get; set; }
    public byte[] Version { get; set; } = [];
}
