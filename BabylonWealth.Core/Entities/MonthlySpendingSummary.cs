namespace BabylonWealth.Core.Entities;

/// <summary>
/// One finished month of spending, saved once. Holds the month's total and one amount per category label
/// (e.g. "Food and drink" = 128.20) — never the individual transactions.
/// </summary>
public class MonthlySpendingSummary : BaseEntity<Guid>
{
    public Guid UserId { get; set; }
    public int Year { get; private set; }
    public int Month { get; private set; }
    public decimal TotalSpent { get; private set; }

    /// <summary>The monthly budget in force when the month was saved, so old months keep their original yardstick.</summary>
    public decimal MonthlyBudget { get; private set; }

    private readonly List<MonthlySpendingCategoryAmount> _categories = [];
    public IReadOnlyList<MonthlySpendingCategoryAmount> Categories => _categories;

    private MonthlySpendingSummary() { }

    public static MonthlySpendingSummary Create(
        Guid userId,
        int year,
        int month,
        decimal totalSpent,
        decimal monthlyBudget,
        IEnumerable<(string Category, decimal Amount)> categories)
    {
        var summary = new MonthlySpendingSummary
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Year = year,
            Month = month,
            TotalSpent = totalSpent,
            MonthlyBudget = monthlyBudget
        };

        foreach (var (category, amount) in categories)
            summary._categories.Add(MonthlySpendingCategoryAmount.Create(category, amount));

        return summary;
    }
}

/// <summary>One category's total inside a <see cref="MonthlySpendingSummary"/>. Stored in its own table, owned by the summary.</summary>
public class MonthlySpendingCategoryAmount
{
    public string Category { get; private set; } = string.Empty;
    public decimal Amount { get; private set; }

    private MonthlySpendingCategoryAmount() { }

    public static MonthlySpendingCategoryAmount Create(string category, decimal amount) =>
        new() { Category = category, Amount = amount };
}
