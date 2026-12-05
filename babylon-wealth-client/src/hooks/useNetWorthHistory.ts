import { useMemo } from 'react';
import { useQuery } from '@tanstack/react-query';
import { fetchNetWorthHistory } from '../api/networth';
import { backfillHistory, withLiveToday } from '../utils/backfillHistory';
import type { TimePeriod } from '../types';

/**
 * Always fetches the full history once (cached), then applies daily
 * backfill on the client based on the selected period.  Each period
 * change is therefore instantaneous — no extra API calls.
 *
 * Pass the live net worth to make today's point show today's value even before today's snapshot is
 * stored (or when it was stored earlier in the day). Omit it to get the stored snapshots only.
 */
export function useNetWorthHistory(
  period: TimePeriod,
  liveLiquid: number | null = null,
  liveTotal: number | null = null,
) {
  const allTimeStart = new Date(2020, 0, 1);
  const today        = new Date();

  const query = useQuery({
    queryKey: ['networth', 'history', 'all'],
    queryFn:  () => fetchNetWorthHistory(allTimeStart, today),
    staleTime: 60_000,
  });

  const data = useMemo(() => {
    // Wait for the stored history so the chart doesn't flash a lone live point first.
    const live =
      query.isSuccess && liveLiquid != null && liveTotal != null
        ? { liquidNetWorth: liveLiquid, totalNetWorth: liveTotal }
        : null;
    return backfillHistory(withLiveToday(query.data ?? [], live), period);
  }, [query.data, query.isSuccess, liveLiquid, liveTotal, period]);

  return { ...query, data };
}
