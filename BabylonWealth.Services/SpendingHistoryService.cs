using BabylonWealth.Core.DTOs.Responses;
using BabylonWealth.Core.Entities;
using BabylonWealth.Core.Exceptions;
using BabylonWealth.Core.Interfaces.Repositories;
using BabylonWealth.Core.Interfaces.Services;

namespace BabylonWealth.Services;

public class SpendingHistoryService : ISpendingHistoryService
{
    /// <summary>
    /// Earliest day of the new month on which last month is saved. A day of margin means the last evening of the
    /// month in the user's own time zone (UTC is hours ahead of the US) and late-posting charges are already in.
    /// </summary>
    private const int FirstCaptureDay = 2;

    private readonly IMonthlySpendingSummaryRepository _repo;
    private readonly IPlaidService _plaid;

    public SpendingHistoryService(IMonthlySpendingSummaryRepository repo, IPlaidService plaid)
    {
        _repo = repo;
        _plaid = plaid;
    }

    public async Task<IEnumerable<MonthlySpendingSummaryDto>> GetHistoryAsync(Guid userId)
    {
        var all = await _repo.GetAllByUserAsync(userId);
        return all
            .OrderByDescending(s => s.Year).ThenByDescending(s => s.Month)
            .Select(ToDto)
            .ToList();
    }

    public async Task<bool> ShouldCaptureAsync(Guid userId, DateOnly todayUtc)
    {
        if (todayUtc.Day < FirstCaptureDay) return false;

        var (year, month) = LastMonth(todayUtc);
        if (await _repo.GetByMonthAsync(userId, year, month) is not null) return false;

        return await _plaid.HasLinkedBanksAsync(userId);
    }

    public async Task<MonthlySpendingSummary> CaptureLastMonthAsync(Guid userId, DateOnly todayUtc)
    {
        var (year, month) = LastMonth(todayUtc);

        var existing = await _repo.GetByMonthAsync(userId, year, month);
        if (existing is not null) return existing;

        if (!await _plaid.HasLinkedBanksAsync(userId))
            throw new ValidationException("No bank is linked, so there is no spending to save.");

        // null = a bank couldn't be read. Saving now would store a month that is missing that bank's spending
        // and, since a month is only saved once, it would stay wrong forever. Skip and let the next tick retry.
        var breakdown = await _plaid.GetMonthBreakdownAsync(userId, year, month)
            ?? throw new ValidationException(
                $"A linked bank couldn't be read, so {month}/{year} was not saved yet. It will be retried.");

        var summary = MonthlySpendingSummary.Create(
            userId,
            year,
            month,
            totalSpent: Math.Round(breakdown.TotalSpent, 2, MidpointRounding.AwayFromZero),
            monthlyBudget: SpendingPlan.MonthlyBudget,
            categories: breakdown.Categories
                .Where(c => c.Total > 0)
                .Select(c => (c.Category, Math.Round(c.Total, 2, MidpointRounding.AwayFromZero))));

        // A month with no spending is still saved (total 0, no categories) so History has no gaps.
        return await _repo.CreateAsync(summary);
    }

    /// <summary>The calendar month before the one containing <paramref name="today"/>.</summary>
    private static (int Year, int Month) LastMonth(DateOnly today)
    {
        var previous = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
        return (previous.Year, previous.Month);
    }

    private static MonthlySpendingSummaryDto ToDto(MonthlySpendingSummary s) => new()
    {
        Id = s.Id,
        Year = s.Year,
        Month = s.Month,
        TotalSpent = s.TotalSpent,
        MonthlyBudget = s.MonthlyBudget,
        SavedAt = s.CreatedAt,
        Categories = s.Categories
            .OrderByDescending(c => c.Amount)
            .Select(c => new CategoryAmountDto
            {
                Category = c.Category,
                Amount = c.Amount,
                Share = s.TotalSpent > 0 ? Math.Round(c.Amount / s.TotalSpent, 4) : 0m
            })
            .ToList()
    };
}
