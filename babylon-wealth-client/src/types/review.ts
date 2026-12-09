// Mirrors BabylonWealth.Core/DTOs/Responses/SpendingReviewDtos.cs and Requests/SpendingReviewRequest.cs exactly.

export type ReviewKind = 'week' | 'month';

export interface SpendingReviewRequest {
  kind: ReviewKind;
  /** Any day inside the week or month to review (yyyy-MM-dd). */
  date: string;
  /** The user's local date (yyyy-MM-dd). */
  today: string;
}

/** One purchase the review commented on. Amount, merchant and date come from the bank data, never from the AI. */
export interface ReviewedChargeDto {
  merchant: string;
  amount: number;
  date: string; // yyyy-MM-dd
  category: string;
  /** One sentence from the AI. */
  comment: string;
}

export interface SpendingReviewResponseDto {
  kind: ReviewKind;
  start: string; // yyyy-MM-dd
  end: string;
  inProgress: boolean;
  /** Computed by the app, not the AI. */
  totalSpent: number;
  chargeCount: number;
  verdict: string;
  liked: ReviewedChargeDto[];
  normal: ReviewedChargeDto[];
  overspent: ReviewedChargeDto[];
  tip: string;
  model: string;
  inputTokens: number;
  outputTokens: number;
  generatedAt: string;
}
