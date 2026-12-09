namespace BabylonWealth.Core.DTOs.Responses;

/// <summary>
/// One AI review. Always the same shape: a score out of 10, an overall summary, a paragraph on the okay purchases,
/// a paragraph on the over-budget or unnecessary ones, then one line each in the spirit of George Kamel and Graham Stephan.
/// </summary>
public class SpendingReviewResponseDto
{
    /// <summary>"week" or "month".</summary>
    public string Kind { get; set; } = string.Empty;
    public DateOnly Start { get; set; }
    public DateOnly End { get; set; }

    /// <summary>True while the week or month hasn't ended yet.</summary>
    public bool InProgress { get; set; }

    /// <summary>Total counted spending in the period — computed by the app, not the AI.</summary>
    public decimal TotalSpent { get; set; }
    public int ChargeCount { get; set; }

    /// <summary>
    /// The budget this period is judged against: that week's target from the Today page's plan
    /// (the first week of a month gets more), or the whole monthly budget for a month.
    /// </summary>
    public decimal Budget { get; set; }

    /// <summary>1–10 (10 = great). Anchored to spending versus <see cref="Budget"/> by the app; null when there was no spending.</summary>
    public int? Score { get; set; }

    /// <summary>Brief overall take on all the purchases together.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Purchases that were okay or normal.</summary>
    public string Okay { get; set; } = string.Empty;

    /// <summary>Purchases that went over budget or weren't necessary, with the reason.</summary>
    public string Overspent { get; set; } = string.Empty;

    /// <summary>One or two sentences in the spirit of George Kamel (imagined, not a real quote).</summary>
    public string KamelSays { get; set; } = string.Empty;

    /// <summary>One sentence in the spirit of Graham Stephan (imagined, not a real quote).</summary>
    public string StephanSays { get; set; } = string.Empty;

    /// <summary>Which model wrote it; empty when no AI call was needed (no charges).</summary>
    public string Model { get; set; } = string.Empty;
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public DateTime GeneratedAt { get; set; }
}
