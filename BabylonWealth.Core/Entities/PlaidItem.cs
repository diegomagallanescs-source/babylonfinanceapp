namespace BabylonWealth.Core.Entities;

/// <summary>
/// One Plaid "Item" — a user's login at a single institution (Chase, Fidelity, etc.).
/// Holds the long-lived access token (encrypted at rest) used to pull accounts and transactions.
/// The raw access token never leaves the server and is never serialized to a DTO.
/// </summary>
public class PlaidItem : BaseEntity<Guid>
{
    public Guid UserId { get; set; }

    /// <summary>Plaid's own identifier for the Item (item_id).</summary>
    public string PlaidItemId { get; private set; } = string.Empty;

    /// <summary>AES-GCM encrypted access token. Decrypt only inside PlaidService.</summary>
    public string EncryptedAccessToken { get; private set; } = string.Empty;

    public string? InstitutionId { get; private set; }
    public string InstitutionName { get; private set; } = string.Empty;

    /// <summary>"sandbox" or "production" — an Item only works in the environment that created it.</summary>
    public string Environment { get; private set; } = string.Empty;

    private PlaidItem() { }

    public static PlaidItem Create(
        Guid userId,
        string plaidItemId,
        string encryptedAccessToken,
        string? institutionId,
        string institutionName,
        string environment)
    {
        return new PlaidItem
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            PlaidItemId = plaidItemId,
            EncryptedAccessToken = encryptedAccessToken,
            InstitutionId = institutionId,
            InstitutionName = string.IsNullOrWhiteSpace(institutionName) ? "Linked bank" : institutionName.Trim(),
            Environment = environment
        };
    }
}
