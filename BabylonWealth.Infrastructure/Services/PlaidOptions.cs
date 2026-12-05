namespace BabylonWealth.Infrastructure.Services;

/// <summary>
/// Bound from the "Plaid" config section. Secrets never live in appsettings.json:
/// locally use `dotnet user-secrets`; on Railway use env vars (Plaid__ClientId, Plaid__Secret, …).
/// </summary>
public class PlaidOptions
{
    public const string SectionName = "Plaid";

    public string ClientId { get; set; } = string.Empty;

    /// <summary>The secret matching <see cref="Environment"/> — Plaid issues a different one per environment.</summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary>"sandbox" (fake banks) or "production" (real banks; the Trial plan uses this).</summary>
    public string Environment { get; set; } = "sandbox";

    /// <summary>Required for OAuth banks (Chase, Capital One…). Must be registered in the Plaid dashboard.</summary>
    public string? RedirectUri { get; set; }

    /// <summary>Base64 of 32 random bytes — encrypts access tokens at rest.</summary>
    public string TokenEncryptionKey { get; set; } = string.Empty;
}
