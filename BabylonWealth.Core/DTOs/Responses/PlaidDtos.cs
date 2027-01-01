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

/// <summary>
/// Cash, card and loan balances summed across every linked bank — the inputs to a daily snapshot.
/// Cards and loans are amounts OWED (positive).
/// </summary>
public record PlaidBalanceSummaryDto
{
    public bool HasLinkedBanks { get; init; }
    /// <summary>
    /// False if any linked bank failed to load (e.g. it needs a re-login). The totals are then incomplete,
    /// so callers must not record them as a real net balance.
    /// </summary>
    public bool AllBanksReadable { get; init; }
    public decimal CashTotal { get; init; }
    public decimal CreditOwed { get; init; }
    public decimal LoanOwed { get; init; }
    /// <summary>Sum of credit limits across linked cards (0 if none report one).</summary>
    public decimal CreditLimitTotal { get; init; }
    /// <summary>Cash − credit cards owed − loans owed.</summary>
    public decimal NetBalance => CashTotal - CreditOwed - LoanOwed;
}

/// <summary>
/// Net worth for the Portfolio page, derived entirely from linked banks: cash − cards owed − loans owed.
/// Same shape as the ledger-based <see cref="NetWorthResponseDto"/> so the page can swap sources, plus link status.
/// Property equity and manual accounts are not included (TotalNetWorth equals LiquidNetWorth, HasProperties is false).
/// </summary>
public record PlaidNetWorthResponseDto : NetWorthResponseDto
{
    public bool HasLinkedBanks { get; init; }
    /// <summary>False if any linked bank couldn't be read, so the figures may be missing that bank's cash or debt.</summary>
    public bool AllBanksReadable { get; init; }
}

/// <summary>One full calendar month of counted spending, by category — the input to a saved monthly summary.</summary>
public record PlaidMonthBreakdownDto
{
    public int Year { get; init; }
    public int Month { get; init; }
    public decimal TotalSpent { get; init; }
    /// <summary>Biggest first. Same rules as the Today page: transfers and card payments are not spending.</summary>
    public IReadOnlyList<PlaidCategorySpendDto> Categories { get; init; } = [];
}

public record PlaidItemStatusDto
{
    public Guid ItemId { get; init; }
    public string InstitutionName { get; init; } = string.Empty;
    public PlaidItemHealth Health { get; init; }
    public string? Message { get; init; }

    /// <summary>
    /// Null unless live balances were asked for. False = the bank couldn't give one, so Plaid's saved balance
    /// is shown instead and Message says why.
    /// </summary>
    public bool? LiveBalance { get; init; }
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
    /// <summary>Credit limit for credit accounts; null for everything else.</summary>
    public decimal? CreditLimit { get; init; }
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
    /// <summary>Share of this month's spending so far, 0–1.</summary>
    public decimal Share { get; init; }
}

public enum MonthWeekState
{
    /// <summary>The week has fully ended; Spent is final.</summary>
    Past,
    /// <summary>Today falls inside this week; Spent is so far.</summary>
    Current,
    /// <summary>The week hasn't started; Spent is 0 and there is nothing to show yet.</summary>
    Future
}

/// <summary>One Sunday–Saturday slice of the current month (the first and last slices can be partial).</summary>
public record MonthWeekDto
{
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
    /// <summary>Counted charges that fall inside this week (never from neighbouring months).</summary>
    public decimal Spent { get; init; }
    /// <summary>This week's slice of the monthly budget: a fixed amount for the first week, the rest split evenly.</summary>
    public decimal Target { get; init; }
    public MonthWeekState State { get; init; }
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

    /// <summary>
    /// Where the month lands if the rest of it goes to plan: actual spend for finished weeks, the larger of
    /// actual and target for the current week, and the full target for weeks still to come.
    /// </summary>
    public decimal ProjectedMonthTotal { get; init; }
    /// <summary>True when ProjectedMonthTotal does not exceed MonthlyBudget.</summary>
    public bool OnTrack { get; init; }
    /// <summary>Sunday–Saturday slices of the current month only — nothing from neighbouring months.</summary>
    public IReadOnlyList<MonthWeekDto> MonthWeeks { get; init; } = [];
    /// <summary>Every counted charge from the 1st through today, newest first.</summary>
    public IReadOnlyList<PlaidTransactionDto> MonthTransactions { get; init; } = [];

    public decimal TodaySpending { get; init; }
    public decimal Last7DaysSpending { get; init; }
    public decimal Last30DaysSpending { get; init; }
    /// <summary>Average daily spend over the 30-day window — the benchmark for "is today high or low?".</summary>
    public decimal DailyAverage30Days { get; init; }
    /// <summary>Income-category deposits in the last 30 days (paychecks, interest, etc.).</summary>
    public decimal Last30DaysIncome { get; init; }

    public IReadOnlyList<PlaidTransactionDto> TodayTransactions { get; init; } = [];
    /// <summary>
    /// Every category with spending from the 1st through today, biggest first. Totals add up to
    /// SpentThisMonth; the charges inside a category are the MonthTransactions with the same Category.
    /// </summary>
    public IReadOnlyList<PlaidCategorySpendDto> MonthCategories { get; init; } = [];
    public IReadOnlyList<PlaidAccountDto> Accounts { get; init; } = [];
    public IReadOnlyList<PlaidItemStatusDto> Items { get; init; } = [];
}
