import { useEffect, useRef, useState } from 'react';
import { usePlaidLink } from 'react-plaid-link';
import { createPlaidLinkToken } from '../api/plaid';
import { useExchangePlaidToken } from '../hooks/usePlaid';

// OAuth banks (Chase, Capital One…) send the user to their own site and back to our redirect URI.
// Plaid Link must then be re-opened with the SAME link_token, so we keep it across the round trip.
const TOKEN_KEY = 'babylon_plaid_link_token';

const isOAuthReturn = () => new URLSearchParams(window.location.search).has('oauth_state_id');

function readSavedToken(): string | null {
  try { return sessionStorage.getItem(TOKEN_KEY); } catch { return null; }
}
function saveToken(token: string | null) {
  try {
    if (token) sessionStorage.setItem(TOKEN_KEY, token);
    else sessionStorage.removeItem(TOKEN_KEY);
  } catch { /* storage unavailable — OAuth return just won't resume */ }
}

interface Props {
  label?: string;
  className?: string;
}

export function ConnectBankButton({ label = 'Connect a bank', className = 'btn btn--primary' }: Props) {
  const exchange = useExchangePlaidToken();
  const [token, setToken] = useState<string | null>(() => (isOAuthReturn() ? readSavedToken() : null));
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const opened = useRef(false);

  const resuming = isOAuthReturn() && token !== null;

  const { open, ready } = usePlaidLink({
    token,
    receivedRedirectUri: resuming ? window.location.href : undefined,
    onSuccess: (publicToken, metadata) => {
      if (!publicToken) return; // typed nullable by react-plaid-link; Link always sends one on success
      exchange.mutate(
        {
          publicToken,
          institutionName: metadata.institution?.name,
          institutionId: metadata.institution?.institution_id,
        },
        { onError: () => setError('The bank connected, but saving it failed. Please try again.') },
      );
    },
    onExit: (err) => {
      if (err) setError(err.display_message || err.error_message || 'Plaid Link closed with an error.');
    },
    onEvent: (eventName) => {
      // Any terminal event means this link_token is spent.
      if (eventName === 'EXIT' || eventName === 'HANDOFF') {
        saveToken(null);
        setToken(null);
        opened.current = false;
        setBusy(false);
        // Drop ?oauth_state_id=… so a refresh doesn't try to resume a finished flow.
        if (isOAuthReturn()) window.history.replaceState({}, '', window.location.pathname);
      }
    },
  });

  // Open Link once the token is loaded and Plaid's script is ready (including after an OAuth return).
  useEffect(() => {
    if (token && ready && !opened.current) {
      opened.current = true;
      open();
    }
  }, [token, ready, open]);

  const start = async () => {
    setError(null);
    setBusy(true);
    try {
      const { linkToken } = await createPlaidLinkToken();
      saveToken(linkToken);
      setToken(linkToken);
    } catch (e: unknown) {
      const msg = (e as { response?: { data?: { error?: string } } }).response?.data?.error;
      setError(msg ?? 'Could not start Plaid. Check that the server has Plaid configured.');
      setBusy(false);
    }
  };

  return (
    <div className="connect-bank">
      <button className={className} onClick={start} disabled={busy || exchange.isPending}>
        {exchange.isPending ? 'Saving…' : busy ? 'Opening…' : label}
      </button>
      {error && <div className="connect-bank__error" role="alert">{error}</div>}
    </div>
  );
}
