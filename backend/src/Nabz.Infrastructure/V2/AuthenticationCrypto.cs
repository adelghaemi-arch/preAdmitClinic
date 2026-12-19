/*
 File: backend/src/Nabz.Infrastructure/V2/AuthenticationCrypto.cs
 Description: Password derivation and keyed OTP verification without plaintext persistence
 Parent Dependencies: .NET cryptography
*/
using System.Security.Cryptography;
using System.Text;

namespace Nabz.Infrastructure.V2;

public sealed class AuthenticationCrypto
{
    // هزینه مشتق‌سازی ثابت است؛ salt برای هر حساب جدا و کد فعال‌سازی تصادفی است.
    private const int Iterations = 600_000;
    private readonly byte[]? pepper;
    public AuthenticationCrypto(string? base64Pepper)
    {
        if (string.IsNullOrWhiteSpace(base64Pepper)) return;
        try { var key = Convert.FromBase64String(base64Pepper); if (key.Length >= 32) pepper = key; }
        catch (FormatException) { }
    }
    public bool IsConfigured => pepper is not null;
    public static bool IsValidPassword(string? value) => value is { Length: >= 12 and <= 128 };
    public static string NewSecret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public static string NewOtp() => RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    public static string HashSecret(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    public static (string Salt, string Hash) Password(string value)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        return (Convert.ToHexString(salt), Derive(value, salt));
    }
    public static bool VerifyPassword(string value, string? saltHex, string? hash)
    {
        byte[] salt = new byte[16];
        try { if (saltHex is not null) salt = Convert.FromHexString(saltHex); }
        catch (FormatException) { saltHex = null; }
        if (salt.Length != 16) { salt = new byte[16]; saltHex = null; }
        var actual = Derive(value, salt);
        return Equal(actual, hash) && saltHex is not null;
    }
    private static string Derive(string value, byte[] salt) =>
        Convert.ToHexString(Rfc2898DeriveBytes.Pbkdf2(value, salt, Iterations, HashAlgorithmName.SHA256, 32));
    public static bool Equal(string actual, string? expected)
    {
        if (expected is null) return false;
        try { return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(actual), Convert.FromHexString(expected)); }
        catch (FormatException) { return false; }
    }
    private string Mac(string input) => Convert.ToHexString(HMACSHA256.HashData(pepper ?? throw new InvalidOperationException("authentication_not_configured"), Encoding.UTF8.GetBytes(input)));
    public string OtpHash(Guid challengeId, string code) => Mac($"otp:{challengeId:N}:{code}");
    public string MobileHash(string mobile) => Mac("mobile:" + mobile);
}
