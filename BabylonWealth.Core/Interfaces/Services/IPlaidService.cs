using BabylonWealth.Core.DTOs.Requests;
using BabylonWealth.Core.DTOs.Responses;

namespace BabylonWealth.Core.Interfaces.Services;

public interface IPlaidService
{
    /// <summary>Creates a link_token for the signed-in user to open Plaid Link.</summary>
    Task<PlaidLinkTokenResponseDto> CreateLinkTokenAsync(Guid userId);

    /// <summary>Exchanges Plaid Link's public_token and stores the resulting Item (token encrypted).</summary>
    Task<PlaidItemResponseDto> ExchangePublicTokenAsync(Guid userId, ExchangePlaidPublicTokenRequest request);

    /// <summary>Banks the user has linked in the current Plaid environment.</summary>
    Task<IEnumerable<PlaidItemResponseDto>> GetItemsAsync(Guid userId);

    /// <summary>Revokes the Item at Plaid and soft-deletes it locally.</summary>
    Task RemoveItemAsync(Guid userId, Guid id);

    /// <summary>
    /// Live snapshot of today across all linked banks: balances, today's spending, 30-day pace, top categories.
    /// Nothing is persisted — it is computed from Plaid on each call.
    /// </summary>
    /// <param name="today">The user's local date (the browser knows their time zone; the server doesn't).</param>
    Task<TodayInsightsResponseDto> GetTodayInsightsAsync(Guid userId, DateOnly today);
}
