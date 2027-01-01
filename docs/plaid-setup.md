# Plaid setup — Today's Insights

Babylon reads linked banks through Plaid. The server holds the Plaid keys and each bank's access token
(AES-256-GCM encrypted in `PlaidItems`); the browser only ever sees a short-lived `link_token`.

## Environments

| `Plaid:Environment` | Banks | Secret to use |
|---|---|---|
| `sandbox` | Fake test banks (`user_good` / `pass_good`) | Sandbox secret |
| `production` | Real banks. New teams are on the free **Trial plan**: real data, capped at **10 Items**, and `/item/remove` does **not** give a slot back. | Production secret |

Plaid retired its separate Development environment in June 2024 — real-bank testing now happens in Production.
**Build and test the flow in Sandbox first; switch to Production only when linking your real banks** so Items aren't wasted.
Items are stamped with the environment that created them, so Sandbox items never hit the Production API (and vice versa).

## Local configuration (never commit secrets)

Run from the repo root. Replace the values — type them in your own terminal.

```bash
dotnet user-secrets set "Plaid:ClientId" "<client id>" --project BabylonWealth.Api
dotnet user-secrets set "Plaid:Secret" "<secret for the chosen environment>" --project BabylonWealth.Api
dotnet user-secrets set "Plaid:Environment" "sandbox" --project BabylonWealth.Api
```

Also create the token-encryption key (base64 of 32 random bytes) once, in your own terminal. It is never printed:

```powershell
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); dotnet user-secrets set "Plaid:TokenEncryptionKey" ([Convert]::ToBase64String($b)) --project BabylonWealth.Api
```

On startup in Development the API logs where each Plaid setting came from and its length (never the value) —
check that all four `Config Plaid:` lines say `secrets.json`, not `NOT SET`.

## Railway (production API)

Env vars: `Plaid__ClientId`, `Plaid__Secret`, `Plaid__Environment=production`, `Plaid__RedirectUri`,
and a **new** `Plaid__TokenEncryptionKey` — generate with:

```bash
openssl rand -base64 32
```

Losing or changing this key makes stored tokens undecryptable (the bank must be re-linked), so keep a copy in a password manager.

## OAuth banks (Chase, Capital One, Wells Fargo…)

These redirect to the bank's own site and back. Set `Plaid__RedirectUri` to `https://<your-vercel-app>/` (the Today page is the home route; the old `/insights` URL redirects to it with the query string kept)
and register that exact URI in the Plaid dashboard (Developers → API → Allowed redirect URIs).
The client resumes Link automatically when it lands back with `?oauth_state_id=…`.

## Daily net worth snapshots (Portfolio chart)

The Portfolio tab's history is built from one snapshot per day, taken automatically by `SnapshotBackgroundService`
(checks every 6 hours, once per UTC day per user) whether or not the app is open:

`snapshot = cash − credit cards owed − loans owed`, summed across every linked bank (Plaid accounts call only).

- Property equity and manually entered ledger accounts are **not** included; `TotalNetWorth` equals `LiquidNetWorth`.
- A day is **skipped** (logged as a warning, retried on the next tick) if any linked bank can't be read, e.g. it needs a
  re-login — so a missing bank never records a wrong total.
- Users without a linked bank are skipped entirely.
- Balances come from Plaid's cached `accounts/get`, so they can lag the bank by a few hours.
- The UTC date decides "today": after ~4–5 pm Pacific the snapshot belongs to the next UTC day.
- `POST /api/v1/networth/snapshot` takes today's snapshot on demand (same rules).

## Live balances (Refresh button)

- Page loads, the Portfolio tab and the daily snapshot use `accounts/get`: free, but a saved copy Plaid usually updates about once a day.
- **Refresh** on the Today tab uses `accounts/balance/get`, which asks each bank directly. Plaid bills **one call per linked bank per click**
  (its billing page lists Balance as available on Trial plans), so nothing may call it automatically.
- It usually takes about 3 seconds and can take 10 or more. Production limits are 5 calls a minute and 30 an hour per bank.
- If a bank can't answer live, its saved balance is shown and the page says so. A bank that needs a re-login reports that instead.
- New transactions are not forced; they still arrive on Plaid's schedule (one to four times a day).

## Endpoints

```
POST   /plaid/link-token
POST   /plaid/exchange
GET    /plaid/items
DELETE /plaid/items/{id}
GET    /plaid/insights/today?date=yyyy-MM-dd   # user's local date; Plaid's saved balances
GET    /plaid/insights/today?date=…&live=true  # live balances; billed by Plaid, Refresh button only
```

## Not built yet

- Re-login (Link "update mode") when a bank returns `ITEM_LOGIN_REQUIRED` — for now unlink and reconnect.
- Webhooks / incremental `transactions/sync` — insights are computed live from `transactions/get` (last 30 days), nothing is stored.
