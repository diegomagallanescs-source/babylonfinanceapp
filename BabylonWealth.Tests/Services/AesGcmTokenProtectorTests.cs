using BabylonWealth.Core.Exceptions;
using BabylonWealth.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace BabylonWealth.Tests.Services;

public class AesGcmTokenProtectorTests
{
    private static AesGcmTokenProtector Create(string key) =>
        new(Options.Create(new PlaidOptions { TokenEncryptionKey = key }));

    private static string NewKey() => Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    [Fact]
    public void Protect_ThenUnprotect_RoundTripsAndHidesPlaintext()
    {
        var sut = Create(NewKey());

        var cipher = sut.Protect("access-production-abc123");

        Assert.DoesNotContain("abc123", cipher);
        Assert.Equal("access-production-abc123", sut.Unprotect(cipher));
    }

    [Fact]
    public void Protect_SamePlaintextTwice_ProducesDifferentCiphertext()
    {
        var sut = Create(NewKey());

        Assert.NotEqual(sut.Protect("same"), sut.Protect("same"));
    }

    [Fact]
    public void Unprotect_WithDifferentKey_ThrowsValidation()
    {
        var cipher = Create(NewKey()).Protect("secret");

        Assert.Throws<ValidationException>(() => Create(NewKey()).Unprotect(cipher));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-base64!!")]
    [InlineData("c2hvcnQ=")] // valid base64, but only 5 bytes — not a 256-bit key
    public void Protect_WithMissingOrInvalidKey_ThrowsValidation(string key)
    {
        Assert.Throws<ValidationException>(() => Create(key).Protect("x"));
    }
}
