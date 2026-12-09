import { useMutation } from '@tanstack/react-query';
import axios from 'axios';
import { requestSpendingReview } from '../api/review';

/**
 * Asks for an AI review of one week or month. A mutation, not a query: every call costs money, so it only
 * ever runs when the user presses the button — never on page load, focus, or retry.
 */
export function useSpendingReview() {
  return useMutation({ mutationFn: requestSpendingReview, retry: false });
}

/** The server's own message ("AI reviews aren't set up yet…", "Connect a bank…") when it sent one. */
export function reviewErrorMessage(err: unknown): string {
  if (axios.isAxiosError(err)) {
    const message = (err.response?.data as { error?: string } | undefined)?.error;
    if (message) return message;
  }
  return "Couldn't get a review right now. Please try again.";
}
