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

    /// <summary>True if the user has at least one linked bank in the current Plaid environment (database only — no Plaid call).</summary>
    Task<bool> HasLinkedBanksAsync(Guid userId);

    /// <summary>
    /// Current cash, credit-card and loan balances across all linked banks. Uses Plaid's accounts call only
    /// (no transactions), so it is cheap enough to run daily from a background job.
    /// </summary>
    Task<PlaidBalanceSummaryDto> GetBalanceSummaryAsync(Guid userId);

    /// <summary>
    /// Net worth for the Portfolio page: cash − credit cards owed − loans owed from the linked banks,
    /// with credit utilisation from the cards' limits. Same formula the daily snapshot uses.
    /// </summary>
    Task<PlaidNetWorthResponseDto> GetNetWorthAsync(Guid userId);

    /// <summary>
    /// Counted spending for one whole calendar month, by category, using the same rules as the Today page.
    /// Returns null if no bank is linked or any linked bank couldn't be read — callers must not save a partial month.
    /// </summary>
    Task<PlaidMonthBreakdownDto?> GetMonthBreakdownAsync(Guid userId, int year, int month);

    /// <summary>
    /// Every counted charge between two dates (inclusive), newest first, using the same rules as the Today page
    /// (transfers and card payments left out, category overrides applied).
    /// Returns null if no bank is linked or any linked bank couldn't be read.
    /// </summary>
    Task<IReadOnlyList<PlaidTransactionDto>?> GetSpendingChargesAsync(Guid userId, DateOnly start, DateOnly end);

    /// <summary>
    /// Snapshot of today across all linked banks: balances, today's spending, 30-day pace, top categories.
    /// Nothing is persisted — it is computed from Plaid on each call.
    /// </summary>
    /// <param name="today">The user's local date (the browser knows their time zone; the server doesn't).</param>
    /// <param name="liveBalances">
    /// True = read balances from the banks right now (Plaid bills one call per bank). False = Plaid's saved balances, free.
    /// A bank that can't answer live falls back to its saved balance.
    /// </param>
    Task<TodayInsightsResponseDto> GetTodayInsightsAsync(Guid userId, DateOnly today, bool liveBalances = false);
}
