using BabylonWealth.Core.DTOs.Responses;
using BabylonWealth.Core.Entities;
using BabylonWealth.Core.Exceptions;
using BabylonWealth.Core.Interfaces.Repositories;
using BabylonWealth.Core.Interfaces.Services;
using BabylonWealth.Services;
using Moq;

namespace BabylonWealth.Tests.Services;

public class SnapshotServiceTests
{
    private readonly Mock<IPlaidService>       _plaidMock           = new();
    private readonly Mock<INetWorthRepository> _netWorthRepoMock    = new();
    private readonly SnapshotService           _service;
    private readonly Guid                      _userId = Guid.NewGuid();

    public SnapshotServiceTests()
    {
        // Default: the user has a linked bank. Tests that need otherwise override this.
        _plaidMock.Setup(p => p.HasLinkedBanksAsync(_userId)).ReturnsAsync(true);

        _service = new SnapshotService(
            _plaidMock.Object,
            _netWorthRepoMock.Object);
    }

    private void GivenBalances(decimal cash, decimal credit, decimal loans, bool hasBanks = true, bool readable = true) =>
        _plaidMock
            .Setup(p => p.GetBalanceSummaryAsync(_userId))
            .ReturnsAsync(new PlaidBalanceSummaryDto
            {
                HasLinkedBanks = hasBanks,
                AllBanksReadable = readable,
                CashTotal = cash,
                CreditOwed = credit,
                LoanOwed = loans
            });

    // ── TakeSnapshotAsync ─────────────────────────────────────────────────────

    [Fact]
    public async Task TakeSnapshotAsync_WhenSnapshotAlreadyExistsForToday_ReturnsExistingWithoutCreating()
    {
        var existing = NetWorthSnapshot.Create(_userId, 50_000m, 80_000m, 100_000m, 50_000m, 5_000m, 10_000m, 1_000m);

        _netWorthRepoMock
            .Setup(r => r.GetLastSnapshotDateAsync(_userId))
            .ReturnsAsync(DateTime.UtcNow.Date);

        _netWorthRepoMock
            .Setup(r => r.GetLatestSnapshotAsync(_userId))
            .ReturnsAsync(existing);

        var result = await _service.TakeSnapshotAsync(_userId);

        Assert.Equal(existing.Id, result.Id);
        _netWorthRepoMock.Verify(r => r.CreateAsync(It.IsAny<NetWorthSnapshot>()), Times.Never);
        _plaidMock.Verify(p => p.GetBalanceSummaryAsync(It.IsAny<Guid>()), Times.Never); // no needless Plaid call
    }

    [Fact]
    public async Task TakeSnapshotAsync_WhenNoPriorSnapshot_CallsCreateAsyncOnce()
    {
        _netWorthRepoMock
            .Setup(r => r.GetLastSnapshotDateAsync(_userId))
            .ReturnsAsync((DateTime?)null);
        GivenBalances(cash: 3_000m, credit: 500m, loans: 0m);

        _netWorthRepoMock
            .Setup(r => r.CreateAsync(It.IsAny<NetWorthSnapshot>()))
            .ReturnsAsync((NetWorthSnapshot s) => s);

        await _service.TakeSnapshotAsync(_userId);

        _netWorthRepoMock.Verify(r => r.CreateAsync(It.IsAny<NetWorthSnapshot>()), Times.Once);
    }

    [Fact]
    public async Task TakeSnapshotAsync_NewSnapshot_StoresCashMinusCardsMinusLoans()
    {
        _netWorthRepoMock
            .Setup(r => r.GetLastSnapshotDateAsync(_userId))
            .ReturnsAsync((DateTime?)null);
        GivenBalances(cash: 3_227.72m, credit: 52_074.03m, loans: 10_000m);

        NetWorthSnapshot? captured = null;
        _netWorthRepoMock
            .Setup(r => r.CreateAsync(It.IsAny<NetWorthSnapshot>()))
            .Callback<NetWorthSnapshot>(s => captured = s)
            .ReturnsAsync((NetWorthSnapshot s) => s);

        await _service.TakeSnapshotAsync(_userId);

        Assert.NotNull(captured);
        var expected = 3_227.72m - 52_074.03m - 10_000m; // −58,846.31
        Assert.Equal(_userId,           captured.UserId);
        Assert.Equal(expected,          captured.LiquidNetWorth);
        Assert.Equal(expected,          captured.TotalNetWorth);   // no property equity in the bank-based balance
        Assert.Equal(3_227.72m,         captured.TotalAssets);
        Assert.Equal(62_074.03m,        captured.TotalLiabilities);
        Assert.Equal(52_074.03m,        captured.TotalCreditUsed);
        Assert.Equal(0m,                captured.TotalPending);
    }

    [Fact]
    public async Task TakeSnapshotAsync_WithNoLinkedBanks_ThrowsAndCreatesNothing()
    {
        _netWorthRepoMock.Setup(r => r.GetLastSnapshotDateAsync(_userId)).ReturnsAsync((DateTime?)null);
        GivenBalances(0m, 0m, 0m, hasBanks: false);

        await Assert.ThrowsAsync<ValidationException>(() => _service.TakeSnapshotAsync(_userId));

        _netWorthRepoMock.Verify(r => r.CreateAsync(It.IsAny<NetWorthSnapshot>()), Times.Never);
    }

    [Fact]
    public async Task TakeSnapshotAsync_WhenABankCannotBeRead_ThrowsInsteadOfRecordingAWrongTotal()
    {
        _netWorthRepoMock.Setup(r => r.GetLastSnapshotDateAsync(_userId)).ReturnsAsync((DateTime?)null);
        // One bank loaded, one didn't: these totals are missing the second bank's money and debt.
        GivenBalances(cash: 1_000m, credit: 0m, loans: 0m, readable: false);

        await Assert.ThrowsAsync<ValidationException>(() => _service.TakeSnapshotAsync(_userId));

        _netWorthRepoMock.Verify(r => r.CreateAsync(It.IsAny<NetWorthSnapshot>()), Times.Never);
    }

    // ── ShouldTakeSnapshotAsync ───────────────────────────────────────────────

    [Fact]
    public async Task ShouldTakeSnapshotAsync_WhenNeverSnapped_ReturnsTrue()
    {
        _netWorthRepoMock
            .Setup(r => r.GetLastSnapshotDateAsync(_userId))
            .ReturnsAsync((DateTime?)null);

        var result = await _service.ShouldTakeSnapshotAsync(_userId);

        Assert.True(result);
    }

    [Fact]
    public async Task ShouldTakeSnapshotAsync_WithNoLinkedBanks_ReturnsFalse()
    {
        _plaidMock.Setup(p => p.HasLinkedBanksAsync(_userId)).ReturnsAsync(false);
        _netWorthRepoMock.Setup(r => r.GetLastSnapshotDateAsync(_userId)).ReturnsAsync((DateTime?)null);

        Assert.False(await _service.ShouldTakeSnapshotAsync(_userId));
    }

    [Fact]
    public async Task ShouldTakeSnapshotAsync_WhenLastSnapshotIsToday_ReturnsFalse()
    {
        _netWorthRepoMock
            .Setup(r => r.GetLastSnapshotDateAsync(_userId))
            .ReturnsAsync(DateTime.UtcNow.Date);

        var result = await _service.ShouldTakeSnapshotAsync(_userId);

        Assert.False(result);
    }

    [Fact]
    public async Task ShouldTakeSnapshotAsync_WhenLastSnapshotIsYesterday_ReturnsTrue()
    {
        _netWorthRepoMock
            .Setup(r => r.GetLastSnapshotDateAsync(_userId))
            .ReturnsAsync(DateTime.UtcNow.Date.AddDays(-1));

        var result = await _service.ShouldTakeSnapshotAsync(_userId);

        Assert.True(result);
    }

    // ── GetHistoryAsync ───────────────────────────────────────────────────────

    [Fact]
    public async Task GetHistoryAsync_MapsSnapshotFieldsToHistoryPointDto()
    {
        var snapshot = NetWorthSnapshot.Create(_userId, 60_000m, 95_000m, 115_000m, 55_000m, 6_000m, 12_000m, 500m);
        snapshot.AddAnnotation("Year-end review");

        _netWorthRepoMock
            .Setup(r => r.GetHistoryAsync(_userId, It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync([snapshot]);

        var result = (await _service.GetHistoryAsync(_userId, DateTime.UtcNow.AddDays(-30), DateTime.UtcNow)).ToList();

        Assert.Single(result);
        Assert.Equal(60_000m, result[0].LiquidNetWorth);
        Assert.Equal(95_000m, result[0].TotalNetWorth);
        Assert.Equal("Year-end review", result[0].Annotation);
    }

    [Fact]
    public async Task GetHistoryAsync_WithNoAnnotation_AnnotationIsNull()
    {
        var snapshot = NetWorthSnapshot.Create(_userId, 30_000m, 30_000m, 50_000m, 20_000m, 0m, 0m, 0m);

        _netWorthRepoMock
            .Setup(r => r.GetHistoryAsync(_userId, It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync([snapshot]);

        var result = (await _service.GetHistoryAsync(_userId, DateTime.MinValue, DateTime.UtcNow)).ToList();

        Assert.Single(result);
        Assert.Null(result[0].Annotation);
    }

    // ── AnnotateSnapshotAsync ─────────────────────────────────────────────────

    [Fact]
    public async Task AnnotateSnapshotAsync_WhenSnapshotExists_CallsAnnotateWithCorrectId()
    {
        var snapshot = NetWorthSnapshot.Create(_userId, 50_000m, 80_000m, 100_000m, 50_000m, 5_000m, 10_000m, 0m);

        _netWorthRepoMock
            .Setup(r => r.GetHistoryAsync(_userId, DateTime.MinValue, It.IsAny<DateTime>()))
            .ReturnsAsync([snapshot]);

        await _service.AnnotateSnapshotAsync(_userId, DateTime.UtcNow, "Paid off car loan");

        _netWorthRepoMock.Verify(r => r.AnnotateAsync(snapshot.Id, _userId, "Paid off car loan"), Times.Once);
    }

    [Fact]
    public async Task AnnotateSnapshotAsync_WhenNoSnapshotsExist_DoesNotCallAnnotate()
    {
        _netWorthRepoMock
            .Setup(r => r.GetHistoryAsync(_userId, DateTime.MinValue, It.IsAny<DateTime>()))
            .ReturnsAsync([]);

        await _service.AnnotateSnapshotAsync(_userId, DateTime.UtcNow, "Some note");

        _netWorthRepoMock.Verify(
            r => r.AnnotateAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>()),
            Times.Never);
    }
}
