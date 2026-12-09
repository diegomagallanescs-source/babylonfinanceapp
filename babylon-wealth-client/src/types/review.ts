// Mirrors BabylonWealth.Core/DTOs/Responses/SpendingReviewDtos.cs and Requests/SpendingReviewRequest.cs exactly.

export type ReviewKind = 'week' | 'month';

export interface SpendingReviewRequest {
  kind: ReviewKind;
  /** Any day inside the week or month to review (yyyy-MM-dd). */
  date: string;
  /** The user's local date (yyyy-MM-dd). */
  today: string;
}

/** Always the same shape: score, summary, okay purchases, over-budget purchases, then one line each from the two mentors. */
export interface SpendingReviewResponseDto {
  kind: ReviewKind;
  start: string; // yyyy-MM-dd
  end: string;
  inProgress: boolean;
  /** Computed by the app, not the AI. */
  totalSpent: number;
  chargeCount: number;
  /** What this period is judged against: that week's target, or the monthly budget. */
  budget: number;
  /** 1–10 (10 = great); null when there was no spending to judge. */
  score: number | null;
  summary: string;
  okay: string;
  overspent: string;
  /** One or two sentences in the spirit of George Kamel (imagined, not a real quote). */
  kamelSays: string;
  /** One sentence in the spirit of Graham Stephan (imagined, not a real quote). */
  stephanSays: string;
  model: string;
  inputTokens: number;
  outputTokens: number;
  generatedAt: string;
}
