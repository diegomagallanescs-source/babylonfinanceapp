namespace BabylonWealth.Services;

/// <summary>The spending plan's fixed numbers, in one place so the Today page and saved history agree.</summary>
public static class SpendingPlan
{
    /// <summary>Monthly spending budget behind "Left to Spend" and the On track badge.</summary>
    public const decimal MonthlyBudget = 7000m;

    /// <summary>Target for the first week of every month (rent and groceries land early); the rest is split evenly.</summary>
    public const decimal FirstWeekBudget = 3000m;
}
