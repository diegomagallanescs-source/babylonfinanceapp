using BabylonWealth.Core.DTOs.Responses;

namespace BabylonWealth.Services;

/// <summary>
/// Splits the current month into Sunday–Saturday weeks, gives each week a budget target, totals spending
/// per week, and projects the month-end total. Pure functions of (spending, today, budgets) so the math is testable.
/// </summary>
public static class MonthSpendingPlanner
{
    public record MonthPlan(
        IReadOnlyList<MonthWeekDto> Weeks,
        decimal SpentThisMonth,
        decimal ProjectedTotal,
        bool OnTrack);

    /// <param name="spending">Counted charges (positive amounts); anything outside the current month is ignored.</param>
    /// <param name="today">The user's local date. Spending after today is ignored.</param>
    /// <param name="budget">Monthly ceiling; the month is "on track" while the projection stays at or under it.</param>
    /// <param name="firstWeekBudget">Target for the month's first week (rent and groceries land early); the rest is split evenly.</param>
    public static MonthPlan Build(
        IEnumerable<(DateOnly Date, decimal Amount)> spending,
        DateOnly today,
        decimal budget,
        decimal firstWeekBudget)
    {
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var monthEnd = new DateOnly(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month));

        // Only the current month, up to today — never Nov 29–30 or Jan 1–2 bleeding into a December view.
        var inMonth = spending.Where(s => s.Date >= monthStart && s.Date <= today).ToList();
        var spent = inMonth.Sum(s => s.Amount);

        var ranges = WeekRanges(monthStart, monthEnd);
        var targets = WeeklyTargets(ranges.Count, budget, firstWeekBudget);

        var weeks = new List<MonthWeekDto>();
        decimal projected = 0m;
        for (var i = 0; i < ranges.Count; i++)
        {
            var (start, end) = ranges[i];
            var weekSpent = inMonth.Where(s => s.Date >= start && s.Date <= end).Sum(s => s.Amount);
            var target = targets[i];

            MonthWeekState state;
            if (end < today) state = MonthWeekState.Past;
            else if (start <= today) state = MonthWeekState.Current;
            else state = MonthWeekState.Future;

            // Finished weeks count what really happened; the current week can't come in under its target
            // yet (it isn't over), only over it; weeks to come are assumed to hit their target.
            projected += state switch
            {
                MonthWeekState.Past => weekSpent,
                MonthWeekState.Current => Math.Max(weekSpent, target),
                _ => target
            };

            weeks.Add(new MonthWeekDto
            {
                StartDate = start,
                EndDate = end,
                Spent = Round(weekSpent),
                Target = target,
                State = state
            });
        }

        var projectedTotal = Round(projected);
        return new MonthPlan(weeks, Round(spent), projectedTotal, projectedTotal <= budget);
    }

    /// <summary>
    /// First week gets <paramref name="firstWeekBudget"/>; the remaining budget is divided evenly across the other
    /// weeks (rounded down to the cent, with the last week absorbing the leftover cents so targets sum to the budget).
    /// </summary>
    public static IReadOnlyList<decimal> WeeklyTargets(int weekCount, decimal budget, decimal firstWeekBudget)
    {
        if (weekCount <= 1) return [Round(budget)];

        var first = Math.Min(firstWeekBudget, budget);
        var rest = budget - first;
        var others = weekCount - 1;
        var each = Math.Floor(rest / others * 100m) / 100m;

        var targets = new List<decimal> { first };
        for (var i = 0; i < others - 1; i++) targets.Add(each);
        targets.Add(rest - each * (others - 1));
        return targets;
    }

    /// <summary>
    /// The Sunday–Saturday week (cut off at the month's first and last day, exactly like the Today page's weeks)
    /// that contains <paramref name="day"/>, with that week's budget target.
    /// </summary>
    public static (DateOnly Start, DateOnly End, decimal Target) WeekContaining(
        DateOnly day, decimal budget, decimal firstWeekBudget)
    {
        var monthStart = new DateOnly(day.Year, day.Month, 1);
        var monthEnd = new DateOnly(day.Year, day.Month, DateTime.DaysInMonth(day.Year, day.Month));
        var ranges = WeekRanges(monthStart, monthEnd);
        var targets = WeeklyTargets(ranges.Count, budget, firstWeekBudget);

        var i = ranges.FindIndex(r => day >= r.Start && day <= r.End);
        return (ranges[i].Start, ranges[i].End, targets[i]);
    }

    /// <summary>Sunday–Saturday ranges; the first and last can be partial.</summary>
    private static List<(DateOnly Start, DateOnly End)> WeekRanges(DateOnly monthStart, DateOnly monthEnd)
    {
        var ranges = new List<(DateOnly, DateOnly)>();
        for (var start = monthStart; start <= monthEnd;)
        {
            var end = start.AddDays(6 - (int)start.DayOfWeek); // through Saturday
            if (end > monthEnd) end = monthEnd;
            ranges.Add((start, end));
            start = end.AddDays(1);
        }
        return ranges;
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
