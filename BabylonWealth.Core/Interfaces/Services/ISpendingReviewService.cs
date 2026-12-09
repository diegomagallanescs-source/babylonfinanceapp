using BabylonWealth.Core.DTOs.Requests;
using BabylonWealth.Core.DTOs.Responses;

namespace BabylonWealth.Core.Interfaces.Services;

public interface ISpendingReviewService
{
    /// <summary>
    /// Manual, on-demand AI review of one week or month of counted spending: purchases it liked, normal ones,
    /// ones that look like overspending, and what to do better. The app computes every number; the model only judges.
    /// One model call per request, and none if the period has no charges.
    /// </summary>
    Task<SpendingReviewResponseDto> ReviewAsync(Guid userId, SpendingReviewRequest request);
}
