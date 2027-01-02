import { useState } from 'react';

/** 'default' is the order the API sends (accounts by bank, charges newest first). */
export type SortOrder = 'default' | 'high' | 'low';

/** What one more click on a sort button switches to. */
export const NEXT_SORT: Record<SortOrder, SortOrder> = { default: 'high', high: 'low', low: 'default' };

/** Sorts by a money amount without changing the original list. Items with no amount always go last. */
export function sortByAmount<T>(items: T[], amountOf: (item: T) => number | null, order: SortOrder): T[] {
  if (order === 'default') return items;
  return [...items].sort((x, y) => {
    const a = amountOf(x);
    const b = amountOf(y);
    if (a == null || b == null) return Number(a == null) - Number(b == null);
    return order === 'high' ? b - a : a - b;
  });
}

function readSaved(storageKey: string): SortOrder {
  try {
    const saved = localStorage.getItem(storageKey);
    return saved === 'high' || saved === 'low' ? saved : 'default';
  } catch { return 'default'; }
}

/** A sort choice that is remembered between visits. */
export function useSavedSort(storageKey: string): [SortOrder, (next: SortOrder) => void] {
  const [order, setOrder] = useState<SortOrder>(() => readSaved(storageKey));
  const change = (next: SortOrder) => {
    setOrder(next);
    try { localStorage.setItem(storageKey, next); } catch { /* storage unavailable — the choice just won't be remembered */ }
  };
  return [order, change];
}
