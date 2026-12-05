using System.Security.Claims;
using BabylonWealth.Core.DTOs.Responses;
using BabylonWealth.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BabylonWealth.Api.Controllers;

/// <summary>Saved month-by-month spending, for the History tab.</summary>
[ApiController]
[Route("api/v1/history")]
[Authorize]
public class HistoryController : ControllerBase
{
    private readonly ISpendingHistoryService _historyService;

    public HistoryController(ISpendingHistoryService historyService)
    {
        _historyService = historyService;
    }

    /// <summary>
    /// Every saved month, newest first: the month's total and how much went to each category.
    /// A month is saved automatically once it has ended; the month in progress is not included.
    /// </summary>
    /// <response code="200">Saved months (empty until the first month has been saved).</response>
    /// <response code="401">Missing or invalid JWT.</response>
    [HttpGet("spending")]
    [ProducesResponseType(typeof(IEnumerable<MonthlySpendingSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IEnumerable<MonthlySpendingSummaryDto>>> GetSpending()
    {
        return Ok(await _historyService.GetHistoryAsync(GetUserId()));
    }

    private Guid GetUserId() =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
