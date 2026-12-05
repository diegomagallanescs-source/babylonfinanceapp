using BabylonWealth.Core.Entities;
using BabylonWealth.Core.Interfaces.Repositories;
using BabylonWealth.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BabylonWealth.Infrastructure.Repositories;

public class PlaidItemRepository : BaseRepository<PlaidItem, Guid>, IPlaidItemRepository
{
    public PlaidItemRepository(BabylonDbContext context) : base(context) { }

    public async Task<PlaidItem?> GetByPlaidItemIdAsync(Guid userId, string plaidItemId)
    {
        return await _dbSet.FirstOrDefaultAsync(p => p.UserId == userId && p.PlaidItemId == plaidItemId);
    }
}
