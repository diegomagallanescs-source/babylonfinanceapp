using BabylonWealth.Core.DTOs.Responses;
using BabylonWealth.Core.Entities;
using BabylonWealth.Core.Exceptions;
using BabylonWealth.Core.Interfaces.Repositories;
using BabylonWealth.Core.Interfaces.Services;
using BabylonWealth.Services;
using Moq;

namespace BabylonWealth.Tests.Services;

public class SpendingHistoryServiceTests
{
    private static readonly DateOnly Jan2 = new(2027, 1, 2);   // first day December can be saved

    private readonly Mock<IMonthlySpendingSummaryRepository> _repo = new();
    private readonly Mock<IPlaidService> _plaid = new();
    private readonly SpendingHistoryService _service;
    private readonly Guid _userId = Guid.NewGuid();

    public SpendingHistoryServiceTests()
    {
        _plaid.Setup(p => p.HasLinkedBanksAsync(_userId)).ReturnsAsync(true);
        _repo.Setup(r => r.CreateAsync(It.IsAny<MonthlySpendingSummary>())).ReturnsAsync((MonthlySpendingSummary s) => s);
        _service = new SpendingHistoryService(_repo.Object, _plaid.Object);
    }

    private static PlaidMonthBreakdownDto Breakdown(int year, int month, decimal total, params (string Category, decimal Amount)[] cats) =>
        new()
        {
            Year = year,
            Month = month,
            TotalSpent = total,
            Categories = cats.Select(c => new PlaidCategorySpendDto { Category = c.Category, Total = c.Amount }).ToList()
        };

    private void GivenBreakdown(PlaidMonthBreakdownDto? b, int year = 2026, int month = 12) =>
        _plaid.Setup(p => p.GetMonthBreakdownAsync(_userId, year, month)).ReturnsAsync(b);

    // ── ShouldCaptureAsync ────────────────────────────────────

    [Fact]
    public async Task ShouldCaptureAsync_OnTheFirstOfTheMonth_WaitsAFullDay()
    {
        // Midnight UTC on the 1st is still the last afternoon of the month in the US, so it's too early.
        Assert.False(await _service.ShouldCaptureAsync(_userId, new DateOnly(2027, 1, 1)));
    }

    [Fact]
    public async Task ShouldCaptureAsync_FromTheSecond_WhenLastMonthIsMissingAndABankIsLinked_ReturnsTrue()
    {
        _repo.Setup(r => r.GetByMonthAsync(_userId, 2026, 12)).ReturnsAsync((MonthlySpendingSummary?)null);

        Assert.True(await _service.ShouldCaptureAsync(_userId, Jan2));
    }

    [Fact]
    public async Task ShouldCaptureAsync_WhenLastMonthIsAlreadySaved_ReturnsFalse()
    {
        _repo.Setup(r => r.GetByMonthAsync(_userId, 2026, 12))
            .ReturnsAsync(MonthlySpendingSummary.Create(_userId, 2026, 12, 100m, 7000m, []));

        Assert.False(await _service.ShouldCaptureAsync(_userId, Jan2));
    }

    [Fact]
    public async Task ShouldCaptureAsync_WithNoLinkedBank_ReturnsFalse()
    {
        _plaid.Setup(p => p.HasLinkedBanksAsync(_userId)).ReturnsAsync(false);

        Assert.False(await _service.ShouldCaptureAsync(_userId, Jan2));
    }

    // ── CaptureLastMonthAsync ─────────────────────────────────

    [Fact]
    public async Task CaptureLastMonthAsync_SavesTotalBudgetAndOneAmountPerCategory()
    {
        GivenBreakdown(Breakdown(2026, 12, 698.18m,
            ("General merchandise", 237.58m), ("Food and drink", 128.20m), ("Travel", 332.40m)));
        MonthlySpendingSummary? saved = null;
        _repo.Setup(r => r.CreateAsync(It.IsAny<MonthlySpendingSummary>()))
            .Callback<MonthlySpendingSummary>(s => saved = s)
            .ReturnsAsync((MonthlySpendingSummary s) => s);

        await _service.CaptureLastMonthAsync(_userId, Jan2);

        Assert.NotNull(saved);
        Assert.Equal(_userId, saved.UserId);
        Assert.Equal(2026, saved.Year);
        Assert.Equal(12, saved.Month);
        Assert.Equal(698.18m, saved.TotalSpent);
        Assert.Equal(7000m, saved.MonthlyBudget);
        Assert.Equal(
            [("General merchandise", 237.58m), ("Food and drink", 128.20m), ("Travel", 332.40m)],
            saved.Categories.Select(c => (c.Category, c.Amount)));
    }

    [Fact]
    public async Task CaptureLastMonthAsync_InJanuary_SavesDecemberOfThePreviousYear()
    {
        GivenBreakdown(Breakdown(2026, 12, 10m, ("Travel", 10m)));

        var saved = await _service.CaptureLastMonthAsync(_userId, new DateOnly(2027, 1, 15));

        Assert.Equal((2026, 12), (saved.Year, saved.Month));
        _plaid.Verify(p => p.GetMonthBreakdownAsync(_userId, 2026, 12), Times.Once);
    }

    [Fact]
    public async Task CaptureLastMonthAsync_MidYear_SavesTheMonthJustEnded()
    {
        GivenBreakdown(Breakdown(2027, 2, 50m, ("Travel", 50m)), 2027, 2); // February has 28 days

        var saved = await _service.CaptureLastMonthAsync(_userId, new DateOnly(2027, 3, 5));

        Assert.Equal((2027, 2), (saved.Year, saved.Month));
    }

    [Fact]
    public async Task CaptureLastMonthAsync_WhenAlreadySaved_ReturnsItWithoutCallingPlaidOrSavingAgain()
    {
        var existing = MonthlySpendingSummary.Create(_userId, 2026, 12, 100m, 7000m, [("Travel", 100m)]);
        _repo.Setup(r => r.GetByMonthAsync(_userId, 2026, 12)).ReturnsAsync(existing);

        var result = await _service.CaptureLastMonthAsync(_userId, Jan2);

        Assert.Same(existing, result);
        _plaid.Verify(p => p.GetMonthBreakdownAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>()), Times.Never);
        _repo.Verify(r => r.CreateAsync(It.IsAny<MonthlySpendingSummary>()), Times.Never);
    }

    [Fact]
    public async Task CaptureLastMonthAsync_WhenABankCannotBeRead_ThrowsAndSavesNothing()
    {
        GivenBreakdown(null); // Plaid couldn't read every linked bank

        await Assert.ThrowsAsync<ValidationException>(() => _service.CaptureLastMonthAsync(_userId, Jan2));

        _repo.Verify(r => r.CreateAsync(It.IsAny<MonthlySpendingSummary>()), Times.Never);
    }

    [Fact]
    public async Task CaptureLastMonthAsync_WithNoLinkedBank_ThrowsAndSavesNothing()
    {
        _plaid.Setup(p => p.HasLinkedBanksAsync(_userId)).ReturnsAsync(false);

        await Assert.ThrowsAsync<ValidationException>(() => _service.CaptureLastMonthAsync(_userId, Jan2));

        _repo.Verify(r => r.CreateAsync(It.IsAny<MonthlySpendingSummary>()), Times.Never);
    }

    [Fact]
    public async Task CaptureLastMonthAsync_AMonthWithNoSpending_IsStillSaved()
    {
        GivenBreakdown(Breakdown(2026, 12, 0m));

        var saved = await _service.CaptureLastMonthAsync(_userId, Jan2);

        Assert.Equal(0m, saved.TotalSpent);
        Assert.Empty(saved.Categories);
        _repo.Verify(r => r.CreateAsync(It.IsAny<MonthlySpendingSummary>()), Times.Once);
    }

    [Fact]
    public async Task CaptureLastMonthAsync_LeavesOutCategoriesThatNetToZero()
    {
        GivenBreakdown(Breakdown(2026, 12, 50m, ("Travel", 50m), ("Other", 0m)));

        var saved = await _service.CaptureLastMonthAsync(_userId, Jan2);

        Assert.Equal(["Travel"], saved.Categories.Select(c => c.Category));
    }

    // ── GetHistoryAsync ───────────────────────────────────────

    [Fact]
    public async Task GetHistoryAsync_WithNothingSaved_ReturnsEmpty()
    {
        _repo.Setup(r => r.GetAllByUserAsync(_userId)).ReturnsAsync([]);

        Assert.Empty(await _service.GetHistoryAsync(_userId));
    }

    [Fact]
    public async Task GetHistoryAsync_ReturnsNewestMonthFirstAndBiggestCategoryFirstWithShares()
    {
        _repo.Setup(r => r.GetAllByUserAsync(_userId)).ReturnsAsync(
        [
            MonthlySpendingSummary.Create(_userId, 2026, 11, 200m, 7000m, [("Travel", 50m), ("Food and drink", 150m)]),
            MonthlySpendingSummary.Create(_userId, 2026, 12, 400m, 7000m, [("Travel", 400m)]),
            MonthlySpendingSummary.Create(_userId, 2025, 12, 100m, 7000m, [("Travel", 100m)])
        ]);

        var history = (await _service.GetHistoryAsync(_userId)).ToList();

        Assert.Equal([(2026, 12), (2026, 11), (2025, 12)], history.Select(h => (h.Year, h.Month)));

        var nov = history[1];
        Assert.Equal(200m, nov.TotalSpent);
        Assert.Equal(["Food and drink", "Travel"], nov.Categories.Select(c => c.Category));
        Assert.Equal([0.75m, 0.25m], nov.Categories.Select(c => c.Share));
    }

    [Fact]
    public async Task GetHistoryAsync_AZeroSpendMonth_HasNoDivisionByZero()
    {
        _repo.Setup(r => r.GetAllByUserAsync(_userId)).ReturnsAsync(
            [MonthlySpendingSummary.Create(_userId, 2026, 12, 0m, 7000m, [])]);

        var month = Assert.Single(await _service.GetHistoryAsync(_userId));

        Assert.Equal(0m, month.TotalSpent);
        Assert.Empty(month.Categories);
    }
}
