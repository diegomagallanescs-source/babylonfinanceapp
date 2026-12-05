import { ConnectBankButton } from '../../components/ConnectBankButton';
import { PageInfoTooltip } from '../../components/PageInfoTooltip';
import { useRemovePlaidItem, useTodayInsights } from '../../hooks/usePlaid';
import { formatCurrency } from '../../utils/format';
import type {
  PlaidAccountDto,
  PlaidItemStatusDto,
  PlaidTransactionDto,
  TodayInsightsResponseDto,
} from '../../types/plaid';
import './InsightsPage.css';

/** "2026-12-05" → "Dec 5" without a UTC round trip (new Date('2026-12-05') would shift a day west of UTC). */
function shortDate(iso: string): string {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(y, m - 1, d).toLocaleDateString('en-US', { month: 'short', day: 'numeric' });
}

function longDate(iso: string): string {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(y, m - 1, d).toLocaleDateString('en-US', {
    weekday: 'long', month: 'long', day: 'numeric',
  });
}

// ── Today vs. your usual day ──────────────────────────────────

function PaceLine({ today, average }: { today: number; average: number }) {
  if (average <= 0) return <span className="ti-card__sub">No 30-day history yet</span>;
  const diff = today - average;
  const pct = Math.abs(diff / average) * 100;
  if (pct < 10) return <span className="ti-card__sub">About your usual day ({formatCurrency(average)})</span>;
  return (
    <span className={`ti-card__sub ${diff > 0 ? 'ti-neg' : 'ti-pos'}`}>
      {pct.toFixed(0)}% {diff > 0 ? 'above' : 'below'} your {formatCurrency(average)} daily average
    </span>
  );
}

function StatCard({ label, value, sub, tone }: {
  label: string; value: string; sub?: React.ReactNode; tone?: 'pos' | 'neg';
}) {
  return (
    <div className="ti-card">
      <div className="ti-card__label">{label}</div>
      <div className={`ti-card__value${tone ? ` ti-${tone}` : ''}`}>{value}</div>
      {sub && <div>{sub}</div>}
    </div>
  );
}

// ── Transactions ─────────────────────────────────────────────

function TransactionRow({ t }: { t: PlaidTransactionDto }) {
  const moneyIn = t.amount < 0;
  return (
    <li className="ti-txn">
      <div className="ti-txn__main">
        <div className="ti-txn__name">
          {t.name}
          {t.pending && <span className="ti-pill ti-pill--pending">Pending</span>}
        </div>
        <div className="ti-txn__meta">{shortDate(t.date)} · {t.category} · {t.accountName}</div>
      </div>
      <div className={`ti-txn__amount ${moneyIn ? 'ti-pos' : ''}`}>
        {moneyIn ? '+' : '−'}{formatCurrency(Math.abs(t.amount))}
      </div>
    </li>
  );
}

function TransactionList({ items, empty }: { items: PlaidTransactionDto[]; empty: string }) {
  if (items.length === 0) return <p className="ti-empty">{empty}</p>;
  return <ul className="ti-txn-list">{items.map((t) => <TransactionRow key={t.transactionId} t={t} />)}</ul>;
}

// ── Accounts / linked banks ──────────────────────────────────

function AccountsPanel({ accounts }: { accounts: PlaidAccountDto[] }) {
  return (
    <ul className="ti-acct-list">
      {accounts.map((a) => (
        <li key={`${a.itemId}-${a.accountId}`} className="ti-acct">
          <div>
            <div className="ti-acct__name">{a.name}{a.mask && <span className="ti-acct__mask"> ••{a.mask}</span>}</div>
            <div className="ti-acct__meta">{a.institutionName} · {a.subtype ?? a.type}</div>
          </div>
          <div className="ti-acct__bal">
            {a.current == null ? '—' : formatCurrency(a.type === 'credit' ? -a.current : a.current)}
          </div>
        </li>
      ))}
    </ul>
  );
}

const HEALTH_TEXT: Record<PlaidItemStatusDto['health'], string> = {
  Ready: 'Connected',
  Preparing: 'Syncing first transactions…',
  ReauthRequired: 'Needs you to log in again',
  Error: 'Could not load',
};

function BanksPanel({ items }: { items: PlaidItemStatusDto[] }) {
  const remove = useRemovePlaidItem();
  return (
    <ul className="ti-bank-list">
      {items.map((i) => (
        <li key={i.itemId} className="ti-bank">
          <div>
            <div className="ti-bank__name">{i.institutionName}</div>
            <div className={`ti-bank__status ti-bank__status--${i.health.toLowerCase()}`}>
              {HEALTH_TEXT[i.health]}
              {i.health === 'ReauthRequired' && ' — unlink and connect it again'}
              {i.health === 'Error' && i.message ? ` (${i.message})` : ''}
            </div>
          </div>
          <button
            className="btn btn--danger"
            disabled={remove.isPending}
            onClick={() => {
              if (window.confirm(`Unlink ${i.institutionName}? Babylon will stop reading it.`)) remove.mutate(i.itemId);
            }}
          >
            Unlink
          </button>
        </li>
      ))}
    </ul>
  );
}

// ── Page ─────────────────────────────────────────────────────

function Dashboard({ data }: { data: TodayInsightsResponseDto }) {
  const maxShare = Math.max(...data.topCategories.map((c) => c.share), 0.0001);
  const overBudget = data.leftToSpend < 0;
  const monthStart = shortDate(`${data.date.slice(0, 8)}01`);

  return (
    <>
      <section className="ti-grid ti-grid--balances">
        <StatCard
          label="Spent this month"
          value={formatCurrency(data.spentThisMonth)}
          sub={<span className="ti-card__sub">{monthStart} – {shortDate(data.date)}</span>}
        />
        <StatCard
          label="Spent today"
          value={formatCurrency(data.todaySpending)}
          sub={<PaceLine today={data.todaySpending} average={data.dailyAverage30Days} />}
        />
        <StatCard
          label="Left to spend"
          value={formatCurrency(data.leftToSpend)}
          tone={overBudget ? 'neg' : 'pos'}
          sub={
            <span className={`ti-card__sub${overBudget ? ' ti-neg' : ''}`}>
              {overBudget ? 'Over' : 'Of'} your {formatCurrency(data.monthlyBudget)} monthly budget
            </span>
          }
        />
      </section>

      <section className="ti-grid ti-grid--balances">
        <StatCard label="Cash" value={formatCurrency(data.cashTotal)} />
        <StatCard
          label="Credit cards owed"
          value={formatCurrency(data.creditOwed)}
          tone={data.creditOwed > 0 ? 'neg' : undefined}
        />
        <StatCard
          label="Loans owed"
          value={formatCurrency(data.loanOwed)}
          tone={data.loanOwed > 0 ? 'neg' : undefined}
        />
      </section>

      <div className="ti-columns">
        <section className="ti-panel">
          <h2 className="ti-panel__title">Today's transactions</h2>
          <TransactionList items={data.todayTransactions} empty="Nothing posted today yet." />
        </section>

        <section className="ti-panel">
          <h2 className="ti-panel__title">Where the last 30 days went</h2>
          {data.topCategories.length === 0 ? (
            <p className="ti-empty">No spending in the last 30 days.</p>
          ) : (
            <ul className="ti-cat-list">
              {data.topCategories.map((c) => (
                <li key={c.category} className="ti-cat">
                  <div className="ti-cat__row">
                    <span>{c.category}</span>
                    <span>{formatCurrency(c.total)} · {(c.share * 100).toFixed(0)}%</span>
                  </div>
                  <div className="ti-cat__bar"><div className="ti-cat__fill" style={{ width: `${(c.share / maxShare) * 100}%` }} /></div>
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>

      <section className="ti-panel">
        <h2 className="ti-panel__title">Recent activity</h2>
        <TransactionList items={data.recentTransactions} empty="No transactions in the last 30 days." />
      </section>

      <div className="ti-columns">
        <section className="ti-panel">
          <h2 className="ti-panel__title">Accounts</h2>
          <AccountsPanel accounts={data.accounts} />
        </section>
        <section className="ti-panel">
          <h2 className="ti-panel__title">Connected banks</h2>
          <BanksPanel items={data.items} />
          <div className="ti-panel__action"><ConnectBankButton label="Connect another bank" className="btn btn--secondary" /></div>
        </section>
      </div>
    </>
  );
}

export function InsightsPage() {
  const { data, isLoading, isError, refetch, isFetching } = useTodayInsights();

  return (
    <div className="ti-page">
      <header className="ti-header">
        <div>
          <h1 className="ti-title">
            Today's Insights
            <PageInfoTooltip content="Live from your connected banks via Plaid. Transfers between your own accounts and credit-card payments are left out of spending so nothing counts twice. Nothing here is stored — it is pulled fresh each visit." />
          </h1>
          {data && <div className="ti-subtitle">{longDate(data.date)}</div>}
        </div>
        <div className="ti-header__right">
          {data?.environment === 'sandbox' && <span className="ti-pill ti-pill--sandbox">Sandbox · test data</span>}
          {data?.hasLinkedItems && (
            <button className="btn btn--ghost" onClick={() => refetch()} disabled={isFetching}>
              {isFetching ? 'Refreshing…' : 'Refresh'}
            </button>
          )}
        </div>
      </header>

      {isLoading && <p className="ti-empty">Loading today…</p>}
      {isError && <p className="ti-error">Couldn't load insights. Is the API running?</p>}

      {data && !data.hasLinkedItems && (
        <section className="ti-hero">
          <h2>Connect a bank to see today</h2>
          <p>
            Link a checking account or card through Plaid and Babylon will show what you spent today,
            how it compares to your usual day, and where the month is going.
            Your bank login goes to Plaid, never to Babylon.
          </p>
          <ConnectBankButton />
        </section>
      )}

      {data?.hasLinkedItems && <Dashboard data={data} />}
    </div>
  );
}
