namespace BabylonWealth.Core.Interfaces.Services;

/// <summary>Reversible encryption for secrets stored in the database (e.g. Plaid access tokens).</summary>
public interface ITokenProtector
{
    /// <summary>
    /// Throws ValidationException if no usable encryption key is configured. Call this BEFORE any
    /// irreversible step (e.g. Plaid's token exchange) so a missing key can never discard a live token.
    /// </summary>
    void EnsureConfigured();

    string Protect(string plaintext);
    string Unprotect(string protectedValue);
}
