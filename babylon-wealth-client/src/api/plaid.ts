import client from './client';
import type {
  ExchangePlaidPublicTokenRequest,
  PlaidItemResponseDto,
  PlaidLinkTokenResponseDto,
  TodayInsightsResponseDto,
} from '../types/plaid';

export const createPlaidLinkToken = () =>
  client.post<PlaidLinkTokenResponseDto>('/plaid/link-token').then((r) => r.data);

export const exchangePlaidPublicToken = (body: ExchangePlaidPublicTokenRequest) =>
  client.post<PlaidItemResponseDto>('/plaid/exchange', body).then((r) => r.data);

export const fetchPlaidItems = () =>
  client.get<PlaidItemResponseDto[]>('/plaid/items').then((r) => r.data);

export const removePlaidItem = (id: string) => client.delete(`/plaid/items/${id}`);

/** `date` is the user's LOCAL date (yyyy-MM-dd) — the server can't know their time zone. */
export const fetchTodayInsights = (date: string) =>
  client
    .get<TodayInsightsResponseDto>('/plaid/insights/today', { params: { date } })
    .then((r) => r.data);
