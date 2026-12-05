import type { PlaidTransactionDto } from '../../types/plaid';

/** Sum of the charges in a list — the figure shown beside a drill-down so it visibly matches its row. */
export function totalOf(items: PlaidTransactionDto[]): number {
  return items.reduce((sum, t) => sum + t.amount, 0);
}
