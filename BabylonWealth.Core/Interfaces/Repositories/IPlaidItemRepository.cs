using BabylonWealth.Core.Entities;

namespace BabylonWealth.Core.Interfaces.Repositories;

public interface IPlaidItemRepository : IBaseRepository<PlaidItem, Guid>
{
    /// <summary>Finds a user's existing Item by Plaid's item_id — prevents double-saving the same link.</summary>
    Task<PlaidItem?> GetByPlaidItemIdAsync(Guid userId, string plaidItemId);
}
