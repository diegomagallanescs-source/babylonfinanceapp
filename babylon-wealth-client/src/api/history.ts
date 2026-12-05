import client from './client';
import type { MonthlySpendingSummaryDto } from '../types/history';

export const fetchSpendingHistory = () =>
  client.get<MonthlySpendingSummaryDto[]>('/history/spending').then((r) => r.data);
