using BabylonWealth.Core.DTOs.Responses;
using BabylonWealth.Services;

namespace BabylonWealth.Tests.Services;

public class MonthSpendingPlannerTests
{
    private const decimal Budget = 7000m;
    private const decimal FirstWeek = 3000m;

    private static (DateOnly, decimal) S(int y, int m, int d, decimal amount) => (new DateOnly(y, m, d), amount);

    private static IEnumerable<(DateOnly, decimal)> None => [];

    private static MonthSpendingPlanner.MonthPlan Plan(IEnumerable<(DateOnly, decimal)> spending, DateOnly today) =>
        MonthSpendingPlanner.Build(spending, today, Budget, FirstWeek);

    private static string Range(MonthWeekDto w) => $"{w.StartDate.Day}-{w.EndDate.Day}";

    // ── Week boundaries ───────────────────────────────────────

    [Fact]
    public void Build_December2026_SplitsIntoSundayToSaturdayWeeksWithPartialEnds()
    {
        // Dec 1, 2026 is a Tuesday: 1–5, 6–12, 13–19, 20–26, 27–31.
        var plan = Plan(None, new DateOnly(2026, 12, 5));

        Assert.Equal(["1-5", "6-12", "13-19", "20-26", "27-31"], plan.Weeks.Select(Range));
    }

    [Fact]
    public void Build_MonthStartingOnSunday_HasNoShortFirstWeek()
    {
        // Nov 1, 2026 is a Sunday.
        var plan = Plan(None, new DateOnly(2026, 11, 10));

        Assert.Equal(["1-7", "8-14", "15-21", "22-28", "29-30"], plan.Weeks.Select(Range));
    }

    [Fact]
    public void Build_ShortFebruary_StopsAtTheTwentyEighth()
    {
        // Feb 1, 2027 is a Monday, and the month has 28 days.
        var plan = Plan(None, new DateOnly(2027, 2, 10));

        Assert.Equal(["1-6", "7-13", "14-20", "21-27", "28-28"], plan.Weeks.Select(Range));
    }

    // ── Weekly targets ────────────────────────────────────────

    [Fact]
    public void Build_FirstWeekGetsThreeThousandAndTheRestIsSplitEvenly()
    {
        // 7,000 − 3,000 = 4,000 across the 4 remaining weeks → 1,000 each.
        var plan = Plan(None, new DateOnly(2026, 12, 5));

        Assert.Equal([3000m, 1000m, 1000m, 1000m, 1000m], plan.Weeks.Select(w => w.Target));
        Assert.Equal(Budget, plan.Weeks.Sum(w => w.Target));
    }

    [Fact]
    public void Build_FourWeekMonth_SplitsTheRemainderInThirdsWithoutLosingCents()
    {
        // Feb 2026 starts on a Sunday: exactly four full weeks. 4,000 ÷ 3 = 1,333.33…
        var plan = Plan(None, new DateOnly(2026, 2, 10));

        Assert.Equal([3000m, 1333.33m, 1333.33m, 1333.34m], plan.Weeks.Select(w => w.Target));
        Assert.Equal(Budget, plan.Weeks.Sum(w => w.Target));
    }

    [Fact]
    public void WeeklyTargets_WhenBudgetIsSmallerThanFirstWeek_GivesItAllToTheFirstWeek()
    {
        var targets = MonthSpendingPlanner.WeeklyTargets(5, 2000m, 3000m);

        Assert.Equal([2000m, 0m, 0m, 0m, 0m], targets);
    }

    [Fact]
    public void WeeklyTargets_WithASingleWeek_UsesTheWholeBudget()
    {
        Assert.Equal([7000m], MonthSpendingPlanner.WeeklyTargets(1, 7000m, 3000m));
    }

    // ── Only the current month counts ─────────────────────────

    [Fact]
    public void Build_IgnoresSpendingFromNeighbouringMonthsAndFutureDates()
    {
        var plan = Plan(
        [
            S(2026, 11, 29, 500m),  // late November — must not leak into December
            S(2026, 11, 30, 400m),
            S(2026, 12, 1, 30m),    // the 1st counts
            S(2026, 12, 5, 70m),    // today counts
            S(2026, 12, 6, 900m),   // after today — ignored
            S(2027, 1, 1, 800m)     // January — must not leak in either
        ], new DateOnly(2026, 12, 5));

        Assert.Equal(100m, plan.SpentThisMonth);
        Assert.Equal(100m, plan.Weeks[0].Spent);
        Assert.Equal(0m, plan.Weeks.Skip(1).Sum(w => w.Spent));
    }

    [Fact]
    public void Build_PutsEachChargeInItsOwnWeek()
    {
        var plan = Plan(
        [
            S(2026, 12, 5, 10m),   // Sat, week 1–5
            S(2026, 12, 6, 20m),   // Sun, starts week 6–12
            S(2026, 12, 12, 30m),  // Sat, ends week 6–12
            S(2026, 12, 13, 40m)   // Sun, starts week 13–19
        ], new DateOnly(2026, 12, 15));

        Assert.Equal([10m, 50m, 40m], plan.Weeks.Take(3).Select(w => w.Spent));
    }

    // ── Week states ───────────────────────────────────────────

    [Fact]
    public void Build_MarksPastCurrentAndFutureWeeks()
    {
        var plan = Plan(None, new DateOnly(2026, 12, 15));

        Assert.Equal(
            [MonthWeekState.Past, MonthWeekState.Past, MonthWeekState.Current, MonthWeekState.Future, MonthWeekState.Future],
            plan.Weeks.Select(w => w.State));
    }

    [Fact]
    public void Build_FutureWeeksHaveNoSpending()
    {
        var plan = Plan([S(2026, 12, 3, 100m)], new DateOnly(2026, 12, 5));

        Assert.All(plan.Weeks.Where(w => w.State == MonthWeekState.Future), w => Assert.Equal(0m, w.Spent));
    }

    // ── Projection (follows the weekly plan) ──────────────────

    [Fact]
    public void Build_WithNoSpending_ProjectsTheFullBudgetAndIsOnTrack()
    {
        var plan = Plan(None, new DateOnly(2026, 12, 5));

        Assert.Equal(7000m, plan.ProjectedTotal);
        Assert.True(plan.OnTrack); // landing exactly on the budget still counts as on track
    }

    [Fact]
    public void Build_CurrentWeekUnderTarget_DoesNotLowerTheProjectionYet()
    {
        // $698.18 of the $3,000 first week: the week isn't over, so it is still expected to reach $3,000.
        var plan = Plan([S(2026, 12, 3, 698.18m)], new DateOnly(2026, 12, 5));

        Assert.Equal(7000m, plan.ProjectedTotal);
        Assert.True(plan.OnTrack);
    }

    [Fact]
    public void Build_CurrentWeekOverTarget_RaisesTheProjectionAndIsOffTrack()
    {
        var plan = Plan([S(2026, 12, 3, 3200m)], new DateOnly(2026, 12, 5));

        Assert.Equal(7200m, plan.ProjectedTotal); // 3,200 + 4 × 1,000
        Assert.False(plan.OnTrack);
    }

    [Fact]
    public void Build_FinishedWeeksUnderTarget_LowerTheProjection()
    {
        // Dec 15: week 1 closed at 2,000 (target 3,000), week 2 at 500 (target 1,000).
        var plan = Plan([S(2026, 12, 3, 2000m), S(2026, 12, 8, 500m)], new DateOnly(2026, 12, 15));

        // 2,000 + 500 + current week max(0, 1,000) + 1,000 + 1,000
        Assert.Equal(5500m, plan.ProjectedTotal);
        Assert.True(plan.OnTrack);
    }

    [Fact]
    public void Build_FinishedWeeksOverTarget_PushTheMonthOverBudget()
    {
        // Week 1 closed at 3,500 and week 2 at exactly its 1,000 target.
        var plan = Plan([S(2026, 12, 3, 3500m), S(2026, 12, 8, 1000m)], new DateOnly(2026, 12, 15));

        Assert.Equal(7500m, plan.ProjectedTotal); // 3,500 + 1,000 + 1,000 + 1,000 + 1,000
        Assert.False(plan.OnTrack);
    }

    [Fact]
    public void Build_OnFirstOfMonth_TreatsTheFirstWeekAsCurrent()
    {
        var plan = Plan([S(2026, 12, 1, 50m)], new DateOnly(2026, 12, 1));

        Assert.Equal(MonthWeekState.Current, plan.Weeks[0].State);
        Assert.Equal(50m, plan.SpentThisMonth);
        Assert.Equal(7000m, plan.ProjectedTotal);
    }
}
