namespace BabylonWealth.Core.DTOs.Requests;

/// <summary>Asks for an AI review of one week or one month of spending.</summary>
public class SpendingReviewRequest
{
    /// <summary>"week" (Sunday–Saturday) or "month" (calendar month).</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Any day inside the week or month to review (yyyy-MM-dd).</summary>
    public DateOnly Date { get; set; }

    /// <summary>The user's local date. The server doesn't know their time zone; defaults to today (UTC) if omitted.</summary>
    public DateOnly? Today { get; set; }
}
