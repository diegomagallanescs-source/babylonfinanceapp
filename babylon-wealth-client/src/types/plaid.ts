// Mirrors BabylonWealth.Core/DTOs/Responses/PlaidDtos.cs exactly.
import type { NetWorthResponseDto } from './netWorth';

export interface PlaidLinkTokenResponseDto {
  linkToken: string;
  environment: string;
}

/** Portfolio net worth from linked banks only: cash − cards owed − loans owed. */
export interface PlaidNetWorthDto extends NetWorthResponseDto {
  hasLinkedBanks: boolean;
  /** False if a linked bank couldn't be read, so the figures may be missing its cash or debt. */
  allBanksReadable: boolean;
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
  /** Null unless live balances were asked for. False = Plaid's saved balance is shown; `message` says why. */
  liveBalance: boolean | null;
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
  /** 0–1 share of this month's spending so far. */
  share: number;
}

export type MonthWeekState = 'Past' | 'Current' | 'Future';

/** One Sunday–Saturday slice of the current month (first and last can be partial). */
export interface MonthWeekDto {
  startDate: string; // yyyy-MM-dd
  endDate: string;
  spent: number;
  /** This week's slice of the monthly budget ($3,000 first week, the rest split evenly). */
  target: number;
  state: MonthWeekState;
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
  /** Where the month lands if the rest goes to plan (finished weeks as spent, current ≥ target, future = target). */
  projectedMonthTotal: number;
  /** True while projectedMonthTotal ≤ monthlyBudget. */
  onTrack: boolean;
  monthWeeks: MonthWeekDto[];
  /** Every counted charge from the 1st through today, newest first. */
  monthTransactions: PlaidTransactionDto[];
  todaySpending: number;
  last7DaysSpending: number;
  last30DaysSpending: number;
  dailyAverage30Days: number;
  last30DaysIncome: number;
  todayTransactions: PlaidTransactionDto[];
  /** Every category with spending this month, biggest first; totals add up to spentThisMonth. */
  monthCategories: PlaidCategorySpendDto[];
  accounts: PlaidAccountDto[];
  items: PlaidItemStatusDto[];
}

export interface ExchangePlaidPublicTokenRequest {
  publicToken: string;
  institutionName?: string;
  institutionId?: string;
}
