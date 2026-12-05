namespace BabylonWealth.Core.DTOs.Responses;

public record CategoryAmountDto
{
    public string Category { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    /// <summary>This category's share of the month's total, 0–1.</summary>
    public decimal Share { get; init; }
}

/// <summary>A saved month: what was spent and where. Returned by GET /history/spending.</summary>
public record MonthlySpendingSummaryDto
{
    public Guid Id { get; init; }
    public int Year { get; init; }
    public int Month { get; init; }
    public decimal TotalSpent { get; init; }
    public decimal MonthlyBudget { get; init; }
    /// <summary>Biggest category first.</summary>
    public IReadOnlyList<CategoryAmountDto> Categories { get; init; } = [];
    public DateTime SavedAt { get; init; }
}
