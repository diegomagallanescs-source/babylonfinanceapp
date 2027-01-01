using System.Security.Claims;
using BabylonWealth.Core.DTOs.Requests;
using BabylonWealth.Core.DTOs.Responses;
using BabylonWealth.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BabylonWealth.Api.Controllers;

/// <summary>
/// Plaid bank linking and the "Today's Insights" feed.
/// The Plaid access token is held server-side only — no endpoint ever returns it.
/// </summary>
[ApiController]
[Route("api/v1/plaid")]
[Authorize]
public class PlaidController : ControllerBase
{
    private readonly IPlaidService _plaidService;

    public PlaidController(IPlaidService plaidService)
    {
        _plaidService = plaidService;
    }

    /// <summary>Creates a short-lived link_token that opens Plaid Link in the browser.</summary>
    /// <response code="200">Link token and the Plaid environment it belongs to.</response>
    /// <response code="400">Plaid is not configured on the server.</response>
    /// <response code="401">Missing or invalid JWT.</response>
    /// <response code="502">Plaid rejected the request.</response>
    [HttpPost("link-token")]
    [ProducesResponseType(typeof(PlaidLinkTokenResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<PlaidLinkTokenResponseDto>> CreateLinkToken()
    {
        var result = await _plaidService.CreateLinkTokenAsync(GetUserId());
        return Ok(result);
    }

    /// <summary>Exchanges the public_token from Plaid Link and saves the linked bank.</summary>
    /// <response code="201">Bank linked.</response>
    /// <response code="401">Missing or invalid JWT.</response>
    /// <response code="502">Plaid rejected the token.</response>
    [HttpPost("exchange")]
    [ProducesResponseType(typeof(PlaidItemResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<PlaidItemResponseDto>> Exchange([FromBody] ExchangePlaidPublicTokenRequest request)
    {
        var item = await _plaidService.ExchangePublicTokenAsync(GetUserId(), request);
        return CreatedAtAction(nameof(GetItems), new { }, item);
    }

    /// <summary>Banks linked in the current Plaid environment.</summary>
    /// <response code="200">List of linked banks (no tokens).</response>
    /// <response code="401">Missing or invalid JWT.</response>
    [HttpGet("items")]
    [ProducesResponseType(typeof(IEnumerable<PlaidItemResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IEnumerable<PlaidItemResponseDto>>> GetItems()
    {
        return Ok(await _plaidService.GetItemsAsync(GetUserId()));
    }

    /// <summary>Unlinks a bank: revokes it at Plaid and soft-deletes it here.</summary>
    /// <response code="204">Bank unlinked.</response>
    /// <response code="401">Missing or invalid JWT.</response>
    /// <response code="404">Item not found or belongs to another user.</response>
    [HttpDelete("items/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveItem(Guid id)
    {
        await _plaidService.RemoveItemAsync(GetUserId(), id);
        return NoContent();
    }

    /// <summary>
    /// Net worth for the Portfolio page, from linked banks only: cash − credit cards owed − loans owed.
    /// Same formula as the daily snapshots, so the headline always matches the chart's newest point.
    /// </summary>
    /// <response code="200">Net worth plus whether a bank is linked and whether every bank could be read.</response>
    /// <response code="401">Missing or invalid JWT.</response>
    [HttpGet("networth")]
    [ProducesResponseType(typeof(PlaidNetWorthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PlaidNetWorthResponseDto>> GetNetWorth()
    {
        return Ok(await _plaidService.GetNetWorthAsync(GetUserId()));
    }

    /// <summary>Today across all linked banks: balances, today's spending, 30-day pace, top categories.</summary>
    /// <param name="date">The user's local date (yyyy-MM-dd). Defaults to today in UTC.</param>
    /// <param name="live">True reads balances from the banks right now; Plaid bills one call per bank. Only the Refresh button sends it.</param>
    /// <response code="200">Insights computed from Plaid.</response>
    /// <response code="401">Missing or invalid JWT.</response>
    [HttpGet("insights/today")]
    [ProducesResponseType(typeof(TodayInsightsResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TodayInsightsResponseDto>> GetTodayInsights([FromQuery] DateOnly? date, [FromQuery] bool live = false)
    {
        var today = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        return Ok(await _plaidService.GetTodayInsightsAsync(GetUserId(), today, live));
    }

    private Guid GetUserId() =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
