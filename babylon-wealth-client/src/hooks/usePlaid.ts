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

const todayKey = (date: string) => ['plaid', 'insights', date];

/** Loads with Plaid's saved balances (free). For live ones see useRefreshLiveBalances. */
export function useTodayInsights() {
  const date = localDateString();
  return useQuery({
    queryKey: todayKey(date),
    queryFn: () => fetchTodayInsights(date),
    // After a live refresh, hold those balances for a while: an automatic refetch (coming back to the tab,
    // for example) would replace them with Plaid's older saved ones.
    staleTime: (query) => (query.state.data?.items.some((i) => i.liveBalance) ? 30 * 60_000 : 60_000),
    // Plaid prepares a freshly linked bank in the background; poll until every bank is ready.
    refetchInterval: (query) =>
      query.state.data?.items.some((i) => i.health === 'Preparing') ? 5_000 : false,
  });
}

/** The Refresh button: live balances from every linked bank. Plaid bills each call, so never run this automatically. */
export function useRefreshLiveBalances() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (date: string) => fetchTodayInsights(date, true),
    onSuccess: async (data, date) => {
      // An ordinary load still in flight would overwrite the live balances when it lands.
      await qc.cancelQueries({ queryKey: todayKey(date) });
      qc.setQueryData(todayKey(date), data);
    },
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
