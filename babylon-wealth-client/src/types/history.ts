// Mirrors BabylonWealth.Core/DTOs/Responses/SpendingHistoryDtos.cs exactly.

export interface CategoryAmountDto {
  category: string;
  amount: number;
  /** This category's share of the month's total, 0–1. */
  share: number;
}

/** One finished, saved month. */
export interface MonthlySpendingSummaryDto {
  id: string;
  year: number;
  /** 1–12 */
  month: number;
  totalSpent: number;
  /** The budget in force when the month was saved. */
  monthlyBudget: number;
  /** Biggest category first. */
  categories: CategoryAmountDto[];
  savedAt: string;
}
