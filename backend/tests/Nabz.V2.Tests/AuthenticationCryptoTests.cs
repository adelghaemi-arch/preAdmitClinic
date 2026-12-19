/*
 File: backend/tests/Nabz.V2.Tests/AuthenticationCryptoTests.cs
 Description: Independent first factor and keyed challenge tests
 Parent Dependencies: Nabz.Infrastructure, xUnit
*/
using System.Security.Cryptography;
using Nabz.Infrastructure.V2;
using Xunit;

namespace Nabz.V2.Tests;

public sealed class AuthenticationCryptoTests
{
    [Fact]
    public void PasswordSaltIsIndependentAndVerificationRejectsOtherSecrets()
    {
        var a = AuthenticationCrypto.Password("Fixture-password-123");
        var b = AuthenticationCrypto.Password("Fixture-password-123");
        Assert.NotEqual(a.Salt, b.Salt);
        Assert.NotEqual(a.Hash, b.Hash);
        Assert.True(AuthenticationCrypto.VerifyPassword("Fixture-password-123", a.Salt, a.Hash));
        Assert.False(AuthenticationCrypto.VerifyPassword("Other-password-123", a.Salt, a.Hash));
        Assert.False(AuthenticationCrypto.VerifyPassword("Fixture-password-123", null, null));
    }
    [Fact]
    public void OtpHashesAreBoundToChallengeAndConfiguredPepper()
    {
        var crypto = new AuthenticationCrypto(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        var other = new AuthenticationCrypto(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        var id = Guid.NewGuid();
        var hash = crypto.OtpHash(id, "123456");
        Assert.True(AuthenticationCrypto.Equal(hash, crypto.OtpHash(id, "123456")));
        Assert.False(AuthenticationCrypto.Equal(hash, crypto.OtpHash(Guid.NewGuid(), "123456")));
        Assert.False(AuthenticationCrypto.Equal(hash, other.OtpHash(id, "123456")));
        Assert.False(new AuthenticationCrypto(null).IsConfigured);
        Assert.False(new AuthenticationCrypto("invalid").IsConfigured);
    }
}
