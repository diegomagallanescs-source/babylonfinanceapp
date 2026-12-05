// Mirrors BabylonWealth.Core/DTOs/Responses/PlaidDtos.cs exactly.

export interface PlaidLinkTokenResponseDto {
  linkToken: string;
  environment: string;
}

export interface PlaidItemResponseDto {
  id: string;
  institutionName: string;
  environment: string;
  linkedAt: string;
}

export type PlaidItemHealth = 'Ready' | 'Preparing' | 'ReauthRequired' | 'Error';

export interface PlaidItemStatusDto {
  itemId: string;
  institutionName: string;
  health: PlaidItemHealth;
  message: string | null;
}

export interface PlaidAccountDto {
  itemId: string;
  institutionName: string;
  accountId: string;
  name: string;
  mask: string | null;
  type: string;
  subtype: string | null;
  /** For credit accounts this is the amount owed (positive). */
  current: number | null;
  available: number | null;
}

export interface PlaidTransactionDto {
  transactionId: string;
  accountName: string;
  name: string;
  /** Positive = money out, negative = money in. */
  amount: number;
  date: string; // yyyy-MM-dd
  pending: boolean;
  category: string;
}

export interface PlaidCategorySpendDto {
  category: string;
  total: number;
  /** 0–1 share of the last-30-days spending. */
  share: number;
}

export interface TodayInsightsResponseDto {
  date: string;
  hasLinkedItems: boolean;
  environment: string;
  cashTotal: number;
  creditOwed: number;
  /** Amount still owed on loan accounts, shown positive. */
  loanOwed: number;
  investmentTotal: number;
  /** Spending from the 1st of the month through today. */
  spentThisMonth: number;
  monthlyBudget: number;
  /** monthlyBudget − spentThisMonth; negative = over budget. */
  leftToSpend: number;
  todaySpending: number;
  last7DaysSpending: number;
  last30DaysSpending: number;
  dailyAverage30Days: number;
  last30DaysIncome: number;
  todayTransactions: PlaidTransactionDto[];
  recentTransactions: PlaidTransactionDto[];
  topCategories: PlaidCategorySpendDto[];
  accounts: PlaidAccountDto[];
  items: PlaidItemStatusDto[];
}

export interface ExchangePlaidPublicTokenRequest {
  publicToken: string;
  institutionName?: string;
  institutionId?: string;
}
