using BabylonWealth.Core.Entities;
using BabylonWealth.Infrastructure.Persistence;
using BabylonWealth.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace BabylonWealth.Tests.Repositories;

/// <summary>Runs the real EF model (owned category rows, soft-delete filter) against the in-memory provider.</summary>
public class MonthlySpendingSummaryRepositoryTests
{
    private readonly string _dbName = Guid.NewGuid().ToString();
    private readonly Guid _userId = Guid.NewGuid();

    private BabylonDbContext NewContext() =>
        new(new DbContextOptionsBuilder<BabylonDbContext>().UseInMemoryDatabase(_dbName).Options);

    [Fact]
    public async Task CreateAsync_ThenGetByMonthAsync_ReloadsTheTotalAndEveryCategoryAmount()
    {
        await using (var write = NewContext())
        {
            var repo = new MonthlySpendingSummaryRepository(write);
            await repo.CreateAsync(MonthlySpendingSummary.Create(_userId, 2026, 12, 698.18m, 7000m,
                [("General merchandise", 237.58m), ("Food and drink", 128.20m), ("Travel", 332.40m)]));
        }

        await using var read = NewContext(); // a fresh context proves it really round-tripped
        var loaded = await new MonthlySpendingSummaryRepository(read).GetByMonthAsync(_userId, 2026, 12);

        Assert.NotNull(loaded);
        Assert.Equal(698.18m, loaded.TotalSpent);
        Assert.Equal(7000m, loaded.MonthlyBudget);
        // Order isn't guaranteed by the database, so compare sorted by name.
        Assert.Equal(
            [("Food and drink", 128.20m), ("General merchandise", 237.58m), ("Travel", 332.40m)],
            loaded.Categories.Select(c => (c.Category, c.Amount)).OrderBy(c => c.Category));
    }

    [Fact]
    public async Task GetByMonthAsync_IsScopedToTheUserAndTheExactMonth()
    {
        await using var ctx = NewContext();
        var repo = new MonthlySpendingSummaryRepository(ctx);
        await repo.CreateAsync(MonthlySpendingSummary.Create(_userId, 2026, 12, 10m, 7000m, [("Travel", 10m)]));

        Assert.Null(await repo.GetByMonthAsync(_userId, 2026, 11));
        Assert.Null(await repo.GetByMonthAsync(_userId, 2025, 12));
        Assert.Null(await repo.GetByMonthAsync(Guid.NewGuid(), 2026, 12));
    }

    [Fact]
    public async Task GetAllByUserAsync_ReturnsOnlyThisUsersMonths_AndASoftDeletedMonthDisappears()
    {
        await using var ctx = NewContext();
        var repo = new MonthlySpendingSummaryRepository(ctx);
        var keep = await repo.CreateAsync(MonthlySpendingSummary.Create(_userId, 2026, 11, 10m, 7000m, []));
        var gone = await repo.CreateAsync(MonthlySpendingSummary.Create(_userId, 2026, 12, 20m, 7000m, []));
        await repo.CreateAsync(MonthlySpendingSummary.Create(Guid.NewGuid(), 2026, 12, 30m, 7000m, []));

        await repo.SoftDeleteAsync(gone.Id, _userId);

        var all = (await repo.GetAllByUserAsync(_userId)).ToList();
        Assert.Equal([keep.Id], all.Select(s => s.Id));
    }
}
