namespace BabylonWealth.Core.DTOs.Responses;

public record PlaidLinkTokenResponseDto
{
    public string LinkToken { get; init; } = string.Empty;
    public string Environment { get; init; } = string.Empty;
}

/// <summary>A linked bank. Never includes the access token.</summary>
public record PlaidItemResponseDto
{
    public Guid Id { get; init; }
    public string InstitutionName { get; init; } = string.Empty;
    public string Environment { get; init; } = string.Empty;
    public DateTime LinkedAt { get; init; }
}

/// <summary>Health of one linked bank as seen on the latest insights pull.</summary>
public enum PlaidItemHealth
{
    Ready,
    /// <summary>Plaid is still pulling the first batch of transactions (usually seconds to a minute).</summary>
    Preparing,
    /// <summary>The bank needs the user to log in again (ITEM_LOGIN_REQUIRED).</summary>
    ReauthRequired,
    Error
}

public record PlaidItemStatusDto
{
    public Guid ItemId { get; init; }
    public string InstitutionName { get; init; } = string.Empty;
    public PlaidItemHealth Health { get; init; }
    public string? Message { get; init; }
}

public record PlaidAccountDto
{
    public Guid ItemId { get; init; }
    public string InstitutionName { get; init; } = string.Empty;
    public string AccountId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Mask { get; init; }
    public string Type { get; init; } = string.Empty;
    public string? Subtype { get; init; }
    /// <summary>For credit accounts this is the amount owed (positive).</summary>
    public decimal? Current { get; init; }
    public decimal? Available { get; init; }
}

public record PlaidTransactionDto
{
    public string TransactionId { get; init; } = string.Empty;
    public string AccountName { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    /// <summary>Positive = money out, negative = money in (Plaid's convention).</summary>
    public decimal Amount { get; init; }
    public DateOnly Date { get; init; }
    public bool Pending { get; init; }
    public string Category { get; init; } = string.Empty;
}

public record PlaidCategorySpendDto
{
    public string Category { get; init; } = string.Empty;
    public decimal Total { get; init; }
    /// <summary>Share of the last-30-days spending, 0–1.</summary>
    public decimal Share { get; init; }
}

public record TodayInsightsResponseDto
{
    public DateOnly Date { get; init; }
    public bool HasLinkedItems { get; init; }
    public string Environment { get; init; } = string.Empty;

    public decimal CashTotal { get; init; }
    public decimal CreditOwed { get; init; }
    /// <summary>Amount still owed on loan accounts (mortgage, auto, student…), shown positive.</summary>
    public decimal LoanOwed { get; init; }
    public decimal InvestmentTotal { get; init; }

    /// <summary>Spending from the 1st of the current month through today (inclusive).</summary>
    public decimal SpentThisMonth { get; init; }
    public decimal MonthlyBudget { get; init; }
    /// <summary>MonthlyBudget − SpentThisMonth. Negative means over budget.</summary>
    public decimal LeftToSpend { get; init; }

    public decimal TodaySpending { get; init; }
    public decimal Last7DaysSpending { get; init; }
    public decimal Last30DaysSpending { get; init; }
    /// <summary>Average daily spend over the 30-day window — the benchmark for "is today high or low?".</summary>
    public decimal DailyAverage30Days { get; init; }
    /// <summary>Income-category deposits in the last 30 days (paychecks, interest, etc.).</summary>
    public decimal Last30DaysIncome { get; init; }

    public IReadOnlyList<PlaidTransactionDto> TodayTransactions { get; init; } = [];
    public IReadOnlyList<PlaidTransactionDto> RecentTransactions { get; init; } = [];
    public IReadOnlyList<PlaidCategorySpendDto> TopCategories { get; init; } = [];
    public IReadOnlyList<PlaidAccountDto> Accounts { get; init; } = [];
    public IReadOnlyList<PlaidItemStatusDto> Items { get; init; } = [];
}
