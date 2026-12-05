using BabylonWealth.Core.Entities;

namespace BabylonWealth.Core.Interfaces.Repositories;

public interface IMonthlySpendingSummaryRepository : IBaseRepository<MonthlySpendingSummary, Guid>
{
    /// <summary>The saved summary for one calendar month, or null if that month hasn't been saved.</summary>
    Task<MonthlySpendingSummary?> GetByMonthAsync(Guid userId, int year, int month);
}
