import { useQuery } from '@tanstack/react-query';
import { fetchSpendingHistory } from '../api/history';

/** Saved months, newest first. A month is saved by the server once it has ended, so this changes at most monthly. */
export function useSpendingHistory() {
  return useQuery({ queryKey: ['history', 'spending'], queryFn: fetchSpendingHistory, staleTime: 5 * 60_000 });
}
