using System.Security.Cryptography;
using System.Text;
using BabylonWealth.Core.Exceptions;
using BabylonWealth.Core.Interfaces.Services;
using Microsoft.Extensions.Options;

namespace BabylonWealth.Infrastructure.Services;

/// <summary>
/// AES-256-GCM with a key from configuration. Stored format: base64(nonce[12] | tag[16] | ciphertext).
/// A config key (not ASP.NET Data Protection) is used on purpose: Railway containers are ephemeral,
/// so auto-generated Data Protection keys would vanish on redeploy and orphan every stored token.
/// </summary>
public class AesGcmTokenProtector : ITokenProtector
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[]? _key;

    public AesGcmTokenProtector(IOptions<PlaidOptions> options)
    {
        var raw = options.Value.TokenEncryptionKey;
        if (string.IsNullOrWhiteSpace(raw)) return;

        try { _key = Convert.FromBase64String(raw); }
        catch (FormatException) { _key = null; }

        if (_key is { Length: not 32 }) _key = null;
    }

    public void EnsureConfigured() => RequireKey();

    public string Protect(string plaintext)
    {
        var key = RequireKey();
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plain, cipher, tag);

        var output = new byte[NonceSize + TagSize + cipher.Length];
        nonce.CopyTo(output, 0);
        tag.CopyTo(output, NonceSize);
        cipher.CopyTo(output, NonceSize + TagSize);
        return Convert.ToBase64String(output);
    }

    public string Unprotect(string protectedValue)
    {
        var key = RequireKey();
        var data = Convert.FromBase64String(protectedValue);
        if (data.Length < NonceSize + TagSize)
            throw new ValidationException("Stored Plaid token is corrupt.");

        var nonce = data.AsSpan(0, NonceSize);
        var tag = data.AsSpan(NonceSize, TagSize);
        var cipher = data.AsSpan(NonceSize + TagSize);
        var plain = new byte[cipher.Length];

        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, cipher, tag, plain);
        }
        catch (CryptographicException)
        {
            throw new ValidationException(
                "Stored Plaid token could not be decrypted — the encryption key has changed. Re-link the bank.");
        }

        return Encoding.UTF8.GetString(plain);
    }

    private byte[] RequireKey() =>
        _key ?? throw new ValidationException(
            "Plaid:TokenEncryptionKey is missing or invalid. It must be base64 of exactly 32 bytes.");
}
