import client from './client';
import type { SpendingReviewRequest, SpendingReviewResponseDto } from '../types/review';

export const requestSpendingReview = (body: SpendingReviewRequest) =>
  client.post<SpendingReviewResponseDto>('/review/spending', body).then((r) => r.data);
