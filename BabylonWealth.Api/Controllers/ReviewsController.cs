using System.Security.Claims;
using BabylonWealth.Core.DTOs.Requests;
using BabylonWealth.Core.DTOs.Responses;
using BabylonWealth.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BabylonWealth.Api.Controllers;

/// <summary>On-demand AI reviews of spending. Nothing here runs automatically — every call is a button press.</summary>
[ApiController]
[Route("api/v1/review")]
[Authorize]
public class ReviewsController : ControllerBase
{
    private readonly ISpendingReviewService _reviewService;

    public ReviewsController(ISpendingReviewService reviewService)
    {
        _reviewService = reviewService;
    }

    /// <summary>
    /// Reviews one week (Sunday–Saturday) or one calendar month of counted spending with a short AI write-up:
    /// purchases it liked, normal ones, ones that look like overspending, and a tip. Uses one AI call (paid per use).
    /// </summary>
    /// <response code="200">The review.</response>
    /// <response code="400">Bad period, no linked bank, or the AI key isn't configured.</response>
    /// <response code="401">Missing or invalid JWT.</response>
    /// <response code="502">The AI provider failed or has no credits left.</response>
    [HttpPost("spending")]
    [ProducesResponseType(typeof(SpendingReviewResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<SpendingReviewResponseDto>> ReviewSpending([FromBody] SpendingReviewRequest request)
    {
        return Ok(await _reviewService.ReviewAsync(GetUserId(), request));
    }

    private Guid GetUserId() =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
