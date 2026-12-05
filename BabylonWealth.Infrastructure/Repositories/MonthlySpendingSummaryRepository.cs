using BabylonWealth.Core.Entities;
using BabylonWealth.Core.Interfaces.Repositories;
using BabylonWealth.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BabylonWealth.Infrastructure.Repositories;

public class MonthlySpendingSummaryRepository : BaseRepository<MonthlySpendingSummary, Guid>, IMonthlySpendingSummaryRepository
{
    public MonthlySpendingSummaryRepository(BabylonDbContext context) : base(context) { }

    public async Task<MonthlySpendingSummary?> GetByMonthAsync(Guid userId, int year, int month)
    {
        // Owned category rows load with their summary automatically.
        return await _dbSet.FirstOrDefaultAsync(s => s.UserId == userId && s.Year == year && s.Month == month);
    }
}
