namespace BabylonWealth.Core.DTOs.Responses;

/// <summary>One purchase the review commented on. Amount, merchant and date come from the bank data, never from the AI.</summary>
public class ReviewedChargeDto
{
    public string Merchant { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public string Category { get; set; } = string.Empty;

    /// <summary>One sentence from the AI.</summary>
    public string Comment { get; set; } = string.Empty;
}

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

    /// <summary>Short overall take (1–2 sentences).</summary>
    public string Verdict { get; set; } = string.Empty;

    public IReadOnlyList<ReviewedChargeDto> Liked { get; set; } = [];
    public IReadOnlyList<ReviewedChargeDto> Normal { get; set; } = [];
    public IReadOnlyList<ReviewedChargeDto> Overspent { get; set; } = [];

    /// <summary>What to do better next time (1–2 sentences).</summary>
    public string Tip { get; set; } = string.Empty;

    /// <summary>Which model wrote it; empty when no AI call was needed (no charges).</summary>
    public string Model { get; set; } = string.Empty;
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public DateTime GeneratedAt { get; set; }
}
