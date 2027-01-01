using BabylonWealth.Core.DTOs.Requests;
using BabylonWealth.Core.DTOs.Responses;
using BabylonWealth.Core.Entities;
using BabylonWealth.Core.Exceptions;
using BabylonWealth.Core.Interfaces.Repositories;
using BabylonWealth.Core.Interfaces.Services;

namespace BabylonWealth.Services;

public class PlaidService : IPlaidService
{
    private const int WindowDays = 30;

    /// <summary>Monthly spending budget behind "Left to Spend". Change it here.</summary>
    private const decimal MonthlyBudget = SpendingPlan.MonthlyBudget;

    /// <summary>Target for the first week of every month (rent and groceries land early); the rest is split evenly.</summary>
    private const decimal FirstWeekBudget = SpendingPlan.FirstWeekBudget;

    private readonly IPlaidItemRepository _items;
    private readonly IPlaidClient _plaid;
    private readonly ITokenProtector _protector;

    public PlaidService(IPlaidItemRepository items, IPlaidClient plaid, ITokenProtector protector)
    {
        _items = items;
        _plaid = plaid;
        _protector = protector;
    }

    public async Task<PlaidLinkTokenResponseDto> CreateLinkTokenAsync(Guid userId)
    {
        // Fail before the user logs in at their bank if we couldn't save the result anyway.
        _protector.EnsureConfigured();

        var token = await _plaid.CreateLinkTokenAsync(userId);
        return new PlaidLinkTokenResponseDto { LinkToken = token, Environment = _plaid.Environment };
    }

    public async Task<PlaidItemResponseDto> ExchangePublicTokenAsync(Guid userId, ExchangePlaidPublicTokenRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.PublicToken))
            throw new ValidationException("A Plaid public token is required.");

        // The exchange is irreversible — Plaid creates the Item (using one of the plan's slots) and
        // hands back a token we can never fetch again. Prove we can encrypt it first.
        _protector.EnsureConfigured();

        var exchange = await _plaid.ExchangePublicTokenAsync(request.PublicToken);

        // Same bank linked twice (e.g. a double-submitted request) → return what we already have.
        var existing = await _items.GetByPlaidItemIdAsync(userId, exchange.ItemId);
        if (existing is not null)
            return ToDto(existing);

        var item = PlaidItem.Create(
            userId,
            exchange.ItemId,
            _protector.Protect(exchange.AccessToken),
            request.InstitutionId,
            request.InstitutionName ?? string.Empty,
            _plaid.Environment);

        await _items.CreateAsync(item);
        return ToDto(item);
    }

    public async Task<IEnumerable<PlaidItemResponseDto>> GetItemsAsync(Guid userId)
    {
        var items = await CurrentEnvironmentItemsAsync(userId);
        return items.OrderBy(i => i.CreatedAt).Select(ToDto);
    }

    public async Task RemoveItemAsync(Guid userId, Guid id)
    {
        var item = await _items.GetByIdAsync(id, userId)
            ?? throw new NotFoundException(nameof(PlaidItem), id);

        // Revoke at Plaid first so we never keep a live token we've forgotten. If Plaid already
        // dropped it (ITEM_NOT_FOUND) there is nothing to revoke and we just clean up locally.
        if (item.Environment == _plaid.Environment)
        {
            try
            {
                await _plaid.RemoveItemAsync(_protector.Unprotect(item.EncryptedAccessToken));
            }
            catch (PlaidApiException ex) when (ex.ErrorCode == "ITEM_NOT_FOUND") { }
        }

        await _items.SoftDeleteAsync(id, userId);
    }

    public async Task<bool> HasLinkedBanksAsync(Guid userId) =>
        (await CurrentEnvironmentItemsAsync(userId)).Count > 0;

    public async Task<PlaidBalanceSummaryDto> GetBalanceSummaryAsync(Guid userId)
    {
        var items = await CurrentEnvironmentItemsAsync(userId);
        if (items.Count == 0) return new PlaidBalanceSummaryDto();

        var loads = await Task.WhenAll(items.Select(LoadAccountsOnlyAsync));
        var accounts = loads.SelectMany(l => l.Accounts).ToList();

        return new PlaidBalanceSummaryDto
        {
            HasLinkedBanks = true,
            AllBanksReadable = loads.All(l => l.Readable),
            CashTotal = SumCurrent(accounts, "depository"),
            CreditOwed = SumCurrent(accounts, "credit"),
            LoanOwed = SumCurrent(accounts, "loan"),
            CreditLimitTotal = accounts.Where(a => a.Type == "credit").Sum(a => a.CreditLimit ?? 0m)
        };
    }

    public async Task<PlaidNetWorthResponseDto> GetNetWorthAsync(Guid userId)
    {
        var b = await GetBalanceSummaryAsync(userId);
        var net = b.NetBalance;

        return new PlaidNetWorthResponseDto
        {
            HasLinkedBanks = b.HasLinkedBanks,
            AllBanksReadable = b.AllBanksReadable,
            LiquidNetWorth = net,
            TotalNetWorth = net, // no property equity in the bank-based figure
            TotalAssets = b.CashTotal,
            TotalLiabilities = b.CreditOwed + b.LoanOwed,
            TotalCreditUsed = b.CreditOwed,
            TotalCreditLimit = b.CreditLimitTotal,
            CreditUtilizationPercent = b.CreditLimitTotal > 0
                ? Math.Round(b.CreditOwed / b.CreditLimitTotal * 100m, 2)
                : null,
            PendingItemsNet = 0m,
            PropertyEquity = 0m,
            HasProperties = false
        };
    }

    public async Task<PlaidMonthBreakdownDto?> GetMonthBreakdownAsync(Guid userId, int year, int month)
    {
        var items = await CurrentEnvironmentItemsAsync(userId);
        if (items.Count == 0) return null;

        var start = new DateOnly(year, month, 1);
        var end = new DateOnly(year, month, DateTime.DaysInMonth(year, month));

        var loads = await Task.WhenAll(items.Select(i => LoadTransactionsOnlyAsync(i, start, end)));
        if (loads.Any(l => !l.Readable)) return null;

        // Only this calendar month — never the neighbouring days Plaid may return — and only counted spending.
        var charges = loads.SelectMany(l => l.Transactions)
            .Where(t => t.Date >= start && t.Date <= end && IsSpending(t))
            .ToList();
        var total = charges.Sum(t => t.Amount);

        var categories = charges
            .GroupBy(t => PrettyCategory(t.CategoryPrimary))
            .Select(g => new { Category = g.Key, Total = g.Sum(t => t.Amount) })
            .OrderByDescending(g => g.Total)
            .Select(g => new PlaidCategorySpendDto
            {
                Category = g.Category,
                Total = g.Total,
                Share = total > 0 ? Math.Round(g.Total / total, 4) : 0
            })
            .ToList();

        return new PlaidMonthBreakdownDto { Year = year, Month = month, TotalSpent = total, Categories = categories };
    }

    public async Task<IReadOnlyList<PlaidTransactionDto>?> GetSpendingChargesAsync(Guid userId, DateOnly start, DateOnly end)
    {
        var items = await CurrentEnvironmentItemsAsync(userId);
        if (items.Count == 0) return null;

        var loads = await Task.WhenAll(items.Select(i => LoadTransactionsOnlyAsync(i, start, end)));
        if (loads.Any(l => !l.Readable)) return null;

        return loads.SelectMany(l => l.Transactions)
            .Where(t => t.Date >= start && t.Date <= end && IsSpending(t))
            .OrderByDescending(t => t.Date).ThenByDescending(t => t.Amount)
            .Select(t => new PlaidTransactionDto
            {
                TransactionId = t.TransactionId,
                AccountName = "Account", // not needed here — and kept out of anything sent to the AI
                Name = string.IsNullOrWhiteSpace(t.MerchantName) ? t.Name : t.MerchantName,
                Amount = t.Amount,
                Date = t.Date,
                Pending = t.Pending,
                Category = PrettyCategory(t.CategoryPrimary)
            })
            .ToList();
    }

    public async Task<TodayInsightsResponseDto> GetTodayInsightsAsync(Guid userId, DateOnly today, bool liveBalances = false)
    {
        var items = await CurrentEnvironmentItemsAsync(userId);
        if (items.Count == 0)
        {
            return new TodayInsightsResponseDto
            {
                Date = today,
                Environment = _plaid.Environment,
                HasLinkedItems = false
            };
        }

        var windowStart = today.AddDays(-(WindowDays - 1));
        var monthStart = new DateOnly(today.Year, today.Month, 1);

        // Late in a 31-day month the 1st is further back than the 30-day window, so pull whichever is older.
        var fetchStart = monthStart < windowStart ? monthStart : windowStart;
        var loads = await Task.WhenAll(items.Select(i => LoadItemAsync(i, fetchStart, today, liveBalances)));

        var accounts = loads.SelectMany(l => l.Accounts).ToList();
        var accountNames = accounts.ToDictionary(a => a.AccountId, a => a.Name, StringComparer.Ordinal);

        var fetched = loads.SelectMany(l => l.Transactions)
            .Where(t => t.Date >= fetchStart && t.Date <= today)
            .ToList();
        var txns = fetched.Where(t => t.Date >= windowStart).ToList();

        var plan = MonthSpendingPlanner.Build(
            fetched.Where(IsSpending).Select(t => (t.Date, t.Amount)), today, MonthlyBudget, FirstWeekBudget);
        var spentThisMonth = plan.SpentThisMonth;

        var spending = txns.Where(IsSpending).ToList();
        var last7Start = today.AddDays(-6);

        var todaySpending = spending.Where(t => t.Date == today).Sum(t => t.Amount);
        var last7 = spending.Where(t => t.Date >= last7Start).Sum(t => t.Amount);
        var last30 = spending.Sum(t => t.Amount);
        var income = -txns.Where(IsIncome).Sum(t => t.Amount);

        PlaidTransactionDto ToTxnDto(PlaidTransaction t) => new()
        {
            TransactionId = t.TransactionId,
            AccountName = accountNames.GetValueOrDefault(t.AccountId, "Account"),
            Name = t.Name,
            Amount = t.Amount,
            Date = t.Date,
            Pending = t.Pending,
            Category = PrettyCategory(t.CategoryPrimary)
        };

        // Counted charges from the 1st through today — the one list behind the month card, the week
        // drill-down and the category breakdown, so all three always agree.
        var monthCharges = fetched
            .Where(t => t.Date >= monthStart && IsSpending(t))
            .OrderByDescending(t => t.Date).ThenByDescending(t => t.Amount)
            .ToList();

        var monthCategories = monthCharges
            .GroupBy(t => PrettyCategory(t.CategoryPrimary))
            .Select(g => new { Category = g.Key, Total = g.Sum(t => t.Amount) })
            .OrderByDescending(g => g.Total)
            .Select(g => new PlaidCategorySpendDto
            {
                Category = g.Category,
                Total = g.Total,
                Share = spentThisMonth > 0 ? Math.Round(g.Total / spentThisMonth, 4) : 0
            })
            .ToList();

        return new TodayInsightsResponseDto
        {
            Date = today,
            HasLinkedItems = true,
            Environment = _plaid.Environment,
            CashTotal = SumCurrent(accounts, "depository"),
            CreditOwed = SumCurrent(accounts, "credit"),
            LoanOwed = SumCurrent(accounts, "loan"),
            InvestmentTotal = SumCurrent(accounts, "investment"),
            SpentThisMonth = spentThisMonth,
            MonthlyBudget = MonthlyBudget,
            LeftToSpend = MonthlyBudget - spentThisMonth,
            ProjectedMonthTotal = plan.ProjectedTotal,
            OnTrack = plan.OnTrack,
            MonthWeeks = plan.Weeks,
            MonthTransactions = monthCharges.Select(ToTxnDto).ToList(),
            MonthCategories = monthCategories,
            TodaySpending = todaySpending,
            Last7DaysSpending = last7,
            Last30DaysSpending = last30,
            DailyAverage30Days = Math.Round(last30 / WindowDays, 2),
            Last30DaysIncome = income,
            // Counted charges only, so this list adds up to the "Spent today" card.
            TodayTransactions = txns.Where(t => t.Date == today && IsSpending(t))
                .OrderByDescending(t => t.Amount).Select(ToTxnDto).ToList(),
            Accounts = accounts.OrderBy(a => a.InstitutionName).ThenBy(a => a.Name).ToList(),
            Items = loads.Select(l => l.Status).ToList()
        };
    }

    // ── helpers ──────────────────────────────────────────────

    private async Task<List<PlaidItem>> CurrentEnvironmentItemsAsync(Guid userId) =>
        (await _items.GetAllByUserAsync(userId))
            .Where(i => i.Environment == _plaid.Environment)
            .ToList();

    /// <summary>Pulls one bank. A failing bank degrades to a status row — it never fails the whole page.</summary>
    private async Task<ItemLoad> LoadItemAsync(PlaidItem item, DateOnly start, DateOnly end, bool liveBalances)
    {
        try
        {
            var accessToken = _protector.Unprotect(item.EncryptedAccessToken);
            var accountsTask = LoadBalancesAsync(accessToken, liveBalances);
            var txnsTask = _plaid.GetTransactionsAsync(accessToken, start, end);
            await Task.WhenAll(accountsTask, txnsTask);

            var (plaidAccounts, liveError) = accountsTask.Result;
            var status = Status(item, PlaidItemHealth.Ready, liveError) with
            {
                LiveBalance = liveBalances ? liveError is null : null
            };

            return new ItemLoad(status, MapAccounts(item, plaidAccounts), SpendingCategoryRules.Apply(txnsTask.Result));
        }
        catch (PlaidApiException ex)
        {
            var health = ex.ErrorCode switch
            {
                "PRODUCT_NOT_READY" => PlaidItemHealth.Preparing,
                "ITEM_LOGIN_REQUIRED" => PlaidItemHealth.ReauthRequired,
                _ => PlaidItemHealth.Error
            };
            return new ItemLoad(Status(item, health, ex.Message), [], []);
        }
    }

    /// <summary>
    /// Live balances when asked for, otherwise Plaid's saved ones. If the bank can't answer live (too slow, rate
    /// limited, not supported) this falls back to the saved balances and returns the reason in LiveError.
    /// </summary>
    private async Task<(IReadOnlyList<PlaidAccount> Accounts, string? LiveError)> LoadBalancesAsync(string accessToken, bool live)
    {
        string? liveError = null;
        if (live)
        {
            try
            {
                return (await _plaid.GetLiveAccountsAsync(accessToken), null);
            }
            catch (PlaidApiException ex) when (ex.ErrorCode != "ITEM_LOGIN_REQUIRED")
            {
                liveError = ex.Message;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                liveError = "The bank could not be reached in time.";
            }
        }

        return (await _plaid.GetAccountsAsync(accessToken), liveError);
    }

    private static List<PlaidAccountDto> MapAccounts(PlaidItem item, IEnumerable<PlaidAccount> accounts) =>
        accounts.Select(a => new PlaidAccountDto
        {
            ItemId = item.Id,
            InstitutionName = item.InstitutionName,
            AccountId = a.AccountId,
            Name = a.Name,
            Mask = a.Mask,
            Type = a.Type,
            Subtype = a.Subtype,
            Current = a.Current,
            Available = a.Available,
            CreditLimit = a.CreditLimit
        }).ToList();

    /// <summary>Accounts only (no transactions). A failing bank reports Readable = false rather than throwing.</summary>
    private async Task<(bool Readable, List<PlaidAccountDto> Accounts)> LoadAccountsOnlyAsync(PlaidItem item)
    {
        try
        {
            var accessToken = _protector.Unprotect(item.EncryptedAccessToken);
            return (true, MapAccounts(item, await _plaid.GetAccountsAsync(accessToken)));
        }
        catch (PlaidApiException)
        {
            return (false, []);
        }
    }

    /// <summary>Transactions only. A failing bank reports Readable = false rather than throwing.</summary>
    private async Task<(bool Readable, IReadOnlyList<PlaidTransaction> Transactions)> LoadTransactionsOnlyAsync(
        PlaidItem item, DateOnly start, DateOnly end)
    {
        try
        {
            var accessToken = _protector.Unprotect(item.EncryptedAccessToken);
            return (true, SpendingCategoryRules.Apply(await _plaid.GetTransactionsAsync(accessToken, start, end)));
        }
        catch (PlaidApiException)
        {
            return (false, []);
        }
    }

    private static PlaidItemStatusDto Status(PlaidItem item, PlaidItemHealth health, string? message) => new()
    {
        ItemId = item.Id,
        InstitutionName = item.InstitutionName,
        Health = health,
        Message = message
    };

    /// <summary>
    /// Money out, excluding moves between the user's own accounts and credit-card bill payments —
    /// otherwise buying lunch on a card and then paying the card would count the same dollars twice.
    /// </summary>
    private static bool IsSpending(PlaidTransaction t) =>
        t.Amount > 0 && !IsInternalMove(t);

    private static bool IsIncome(PlaidTransaction t) =>
        t.Amount < 0 && t.CategoryPrimary == "INCOME";

    private static bool IsInternalMove(PlaidTransaction t) =>
        t.CategoryPrimary is "TRANSFER_IN" or "TRANSFER_OUT"
        || t.CategoryDetailed == "LOAN_PAYMENTS_CREDIT_CARD_PAYMENT";

    private static decimal SumCurrent(IEnumerable<PlaidAccountDto> accounts, string type) =>
        accounts.Where(a => a.Type == type).Sum(a => a.Current ?? 0m);

    /// <summary>"FOOD_AND_DRINK" → "Food and drink".</summary>
    private static string PrettyCategory(string? primary)
    {
        if (string.IsNullOrWhiteSpace(primary)) return "Other";
        var text = primary.Replace('_', ' ').ToLowerInvariant();
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    private static PlaidItemResponseDto ToDto(PlaidItem i) => new()
    {
        Id = i.Id,
        InstitutionName = i.InstitutionName,
        Environment = i.Environment,
        LinkedAt = i.CreatedAt
    };

    private sealed record ItemLoad(
        PlaidItemStatusDto Status,
        IReadOnlyList<PlaidAccountDto> Accounts,
        IReadOnlyList<PlaidTransaction> Transactions);
}
