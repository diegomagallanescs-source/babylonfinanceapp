import type { PlaidAccountDto } from '../../types/plaid';

/** 'bank' is the order the API sends: bank name, then account name. */
export type AccountSort = 'bank' | 'high' | 'low';

const STORAGE_KEY = 'babylon_account_sort';

export const SORT_LABEL: Record<AccountSort, string> = {
  bank: 'By bank',
  high: 'Highest first',
  low: 'Lowest first',
};

/** What one more click on the sort button switches to. */
export const NEXT_SORT: Record<AccountSort, AccountSort> = { bank: 'high', high: 'low', low: 'bank' };

/** Sorts by balance without changing the original list. Accounts with no balance always go last. */
export function sortAccounts(accounts: PlaidAccountDto[], sort: AccountSort): PlaidAccountDto[] {
  if (sort === 'bank') return accounts;
  return [...accounts].sort((a, b) => {
    if (a.current == null || b.current == null) return Number(a.current == null) - Number(b.current == null);
    return sort === 'high' ? b.current - a.current : a.current - b.current;
  });
}

export function readSavedSort(): AccountSort {
  try {
    const saved = localStorage.getItem(STORAGE_KEY);
    return saved === 'high' || saved === 'low' ? saved : 'bank';
  } catch { return 'bank'; }
}

export function saveSort(sort: AccountSort) {
  try { localStorage.setItem(STORAGE_KEY, sort); } catch { /* storage unavailable — the choice just won't be remembered */ }
}
