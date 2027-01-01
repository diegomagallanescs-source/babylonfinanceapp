namespace BabylonWealth.Core.Interfaces.Services;

/// <summary>
/// Thin wrapper over Plaid's REST API. Implemented in Infrastructure; PlaidService depends on this
/// interface only, so it is fully mockable in tests.
/// </summary>
public interface IPlaidClient
{
    /// <summary>"sandbox" or "production" — the environment this client talks to.</summary>
    string Environment { get; }

    /// <summary>Creates a short-lived link_token the browser hands to Plaid Link.</summary>
    Task<string> CreateLinkTokenAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Swaps the one-time public_token from Plaid Link for a permanent access_token.</summary>
    Task<PlaidTokenExchange> ExchangePublicTokenAsync(string publicToken, CancellationToken ct = default);

    /// <summary>Accounts with Plaid's saved balances. Free, but usually only updated about once a day.</summary>
    Task<IReadOnlyList<PlaidAccount>> GetAccountsAsync(string accessToken, CancellationToken ct = default);

    /// <summary>
    /// Accounts with balances read from the bank right now. Slow (seconds), and Plaid bills every successful
    /// call — only use it when the user explicitly asks, never from a page load or a background job.
    /// </summary>
    Task<IReadOnlyList<PlaidAccount>> GetLiveAccountsAsync(string accessToken, CancellationToken ct = default);

    /// <summary>All transactions between the two dates (inclusive), paged internally.</summary>
    Task<IReadOnlyList<PlaidTransaction>> GetTransactionsAsync(
        string accessToken, DateOnly startDate, DateOnly endDate, CancellationToken ct = default);

    /// <summary>Tells Plaid to revoke the Item. Plaid stops serving data for it.</summary>
    Task RemoveItemAsync(string accessToken, CancellationToken ct = default);
}

public record PlaidTokenExchange(string AccessToken, string ItemId);

/// <summary>Balances use Plaid's own sign: for credit accounts, Current is the amount OWED (positive).</summary>
public record PlaidAccount(
    string AccountId,
    string Name,
    string? OfficialName,
    string? Mask,
    string Type,
    string? Subtype,
    decimal? Current,
    decimal? Available,
    decimal? CreditLimit,
    string? IsoCurrencyCode);

/// <summary>Plaid's sign convention: Amount &gt; 0 is money leaving the account, Amount &lt; 0 is money coming in.</summary>
public record PlaidTransaction(
    string TransactionId,
    string AccountId,
    decimal Amount,
    string Name,
    string? MerchantName,
    DateOnly Date,
    bool Pending,
    string? CategoryPrimary,
    string? CategoryDetailed);
