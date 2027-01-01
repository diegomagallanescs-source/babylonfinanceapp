import client from './client';
import type {
  ExchangePlaidPublicTokenRequest,
  PlaidItemResponseDto,
  PlaidLinkTokenResponseDto,
  PlaidNetWorthDto,
  TodayInsightsResponseDto,
} from '../types/plaid';

export const createPlaidLinkToken = () =>
  client.post<PlaidLinkTokenResponseDto>('/plaid/link-token').then((r) => r.data);

export const exchangePlaidPublicToken = (body: ExchangePlaidPublicTokenRequest) =>
  client.post<PlaidItemResponseDto>('/plaid/exchange', body).then((r) => r.data);

export const fetchPlaidItems = () =>
  client.get<PlaidItemResponseDto[]>('/plaid/items').then((r) => r.data);

export const removePlaidItem = (id: string) => client.delete(`/plaid/items/${id}`);

export const fetchPlaidNetWorth = () =>
  client.get<PlaidNetWorthDto>('/plaid/networth').then((r) => r.data);

/**
 * `date` is the user's LOCAL date (yyyy-MM-dd) — the server can't know their time zone.
 * `live` reads balances from the banks right now. Plaid bills one call per bank, so only the Refresh button passes it.
 */
export const fetchTodayInsights = (date: string, live = false) =>
  client
    .get<TodayInsightsResponseDto>('/plaid/insights/today', { params: live ? { date, live } : { date } })
    .then((r) => r.data);
