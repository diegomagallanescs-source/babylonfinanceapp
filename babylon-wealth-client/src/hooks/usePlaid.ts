import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  exchangePlaidPublicToken,
  fetchPlaidItems,
  fetchPlaidNetWorth,
  fetchTodayInsights,
  removePlaidItem,
} from '../api/plaid';

/** Local calendar date as yyyy-MM-dd (not UTC — "today" means the user's today). */
export function localDateString(d = new Date()): string {
  const mm = String(d.getMonth() + 1).padStart(2, '0');
  const dd = String(d.getDate()).padStart(2, '0');
  return `${d.getFullYear()}-${mm}-${dd}`;
}

export function useTodayInsights() {
  const date = localDateString();
  return useQuery({
    queryKey: ['plaid', 'insights', date],
    queryFn: () => fetchTodayInsights(date),
    staleTime: 60_000,
    // Plaid prepares a freshly linked bank in the background; poll until every bank is ready.
    refetchInterval: (query) =>
      query.state.data?.items.some((i) => i.health === 'Preparing') ? 5_000 : false,
  });
}

/** Net worth for the Portfolio page, derived from linked banks (cash − cards − loans). */
export function usePlaidNetWorth() {
  return useQuery({ queryKey: ['plaid', 'networth'], queryFn: fetchPlaidNetWorth, staleTime: 30_000 });
}

export function usePlaidItems() {
  return useQuery({ queryKey: ['plaid', 'items'], queryFn: fetchPlaidItems, staleTime: 60_000 });
}

export function useExchangePlaidToken() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: exchangePlaidPublicToken,
    onSuccess: () => qc.invalidateQueries({ queryKey: ['plaid'] }),
  });
}

export function useRemovePlaidItem() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: removePlaidItem,
    onSuccess: () => qc.invalidateQueries({ queryKey: ['plaid'] }),
  });
}
