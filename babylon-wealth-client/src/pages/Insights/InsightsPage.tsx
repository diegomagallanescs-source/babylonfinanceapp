import { useState } from 'react';
import { ConnectBankButton } from '../../components/ConnectBankButton';
import { PageInfoTooltip } from '../../components/PageInfoTooltip';
import { useRemovePlaidItem, useTodayInsights } from '../../hooks/usePlaid';
import { formatCurrency } from '../../utils/format';
import type {
  PlaidAccountDto,
  PlaidItemStatusDto,
  TodayInsightsResponseDto,
} from '../../types/plaid';
import { longDate, shortDate } from './dates';
import { MonthCategoriesCard } from './MonthCategoriesCard';
import { MonthlySpendingCard } from './MonthlySpendingCard';
import { ReviewCard } from './ReviewCard';
import { TransactionList } from './TransactionList';
import './InsightsPage.css';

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

// ── Stat cards (some open a detail panel) ────────────────────

const DETAIL_ID = 'ti-detail';

function StatCard({ slot, label, value, sub, tone, active, onClick }: {
  /** Names the card so the phone layout can put it in its own order. */
  slot: PanelKey | 'left';
  label: string;
  value: string;
  sub?: React.ReactNode;
  tone?: 'pos' | 'neg';
  /** Present only for cards that open a detail panel. */
  active?: boolean;
  onClick?: () => void;
}) {
  const body = (
    <>
      <div className="ti-card__label">
        {label}
        {onClick && <span className="ti-card__chevron" aria-hidden="true">{active ? '▴' : '▾'}</span>}
      </div>
      <div className={`ti-card__value${tone ? ` ti-${tone}` : ''}`}>{value}</div>
      {sub && <div>{sub}</div>}
    </>
  );

  if (!onClick) return <div className={`ti-card ti-card--${slot}`}>{body}</div>;

  return (
    <button
      type="button"
      className={`ti-card ti-card--${slot} ti-card--clickable${active ? ' ti-card--active' : ''}`}
      aria-expanded={active}
      aria-controls={DETAIL_ID}
      onClick={onClick}
    >
      {body}
    </button>
  );
}

// ── Accounts / linked banks ──────────────────────────────────

function AccountRow({ a, amount }: { a: PlaidAccountDto; amount: number | null }) {
  return (
    <li className="ti-acct">
      <div>
        <div className="ti-acct__name">{a.name}{a.mask && <span className="ti-acct__mask"> ••{a.mask}</span>}</div>
        <div className="ti-acct__meta">{a.institutionName} · {a.subtype ?? a.type}</div>
      </div>
      <div className="ti-acct__bal">{amount == null ? '—' : formatCurrency(amount)}</div>
    </li>
  );
}

/** The accounts behind one card total, with the balance shown as-is (owed amounts stay positive). */
function BalanceList({ accounts, empty }: { accounts: PlaidAccountDto[]; empty: string }) {
  if (accounts.length === 0) return <p className="ti-empty">{empty}</p>;
  return (
    <ul className="ti-acct-list">
      {accounts.map((a) => <AccountRow key={`${a.itemId}-${a.accountId}`} a={a} amount={a.current} />)}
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

// ── Detail panel under a row of cards ────────────────────────

type PanelKey = 'month' | 'today' | 'cash' | 'credit' | 'loans';

const TOP_PANELS: PanelKey[] = ['month', 'today'];
const BOTTOM_PANELS: PanelKey[] = ['cash', 'credit', 'loans'];

function DetailPanel({ panel, title, total, onClose, children }: {
  /** Which card opened it; the phone layout uses this to keep the panel right under that card. */
  panel: PanelKey; title: string; total: string; onClose: () => void; children: React.ReactNode;
}) {
  return (
    <section id={DETAIL_ID} className={`ti-panel ti-detail ti-detail--${panel}`} aria-label={title}>
      <header className="ti-detail__header">
        <h2 className="ti-panel__title">{title}</h2>
        <div className="ti-detail__right">
          <span className="ti-detail__total">{total}</span>
          <button type="button" className="btn btn--ghost" onClick={onClose} aria-label={`Close ${title}`}>Close</button>
        </div>
      </header>
      {children}
    </section>
  );
}

function PanelBody({ open, data, onClose }: { open: PanelKey; data: TodayInsightsResponseDto; onClose: () => void }) {
  const ofType = (type: string) => data.accounts.filter((a) => a.type === type);
  const withBalance = (type: string) => ofType(type).filter((a) => (a.current ?? 0) !== 0);

  switch (open) {
    case 'month':
      return (
        <DetailPanel panel={open} title="Charges this month" total={formatCurrency(data.spentThisMonth)} onClose={onClose}>
          <TransactionList items={data.monthTransactions} empty="No charges yet this month." />
        </DetailPanel>
      );
    case 'today':
      return (
        <DetailPanel panel={open} title="Charges today" total={formatCurrency(data.todaySpending)} onClose={onClose}>
          <TransactionList items={data.todayTransactions} empty="Nothing spent today yet." />
        </DetailPanel>
      );
    case 'cash':
      return (
        <DetailPanel panel={open} title="Where your cash is" total={formatCurrency(data.cashTotal)} onClose={onClose}>
          <BalanceList accounts={ofType('depository')} empty="No checking or savings accounts linked." />
        </DetailPanel>
      );
    case 'credit':
      return (
        <DetailPanel panel={open} title="Cards with a balance" total={formatCurrency(data.creditOwed)} onClose={onClose}>
          <BalanceList accounts={withBalance('credit')} empty="No credit cards with a balance." />
        </DetailPanel>
      );
    case 'loans':
      return (
        <DetailPanel panel={open} title="Loans with a balance" total={formatCurrency(data.loanOwed)} onClose={onClose}>
          <BalanceList accounts={withBalance('loan')} empty="No loans with a balance. Plaid only shows loans your bank shares." />
        </DetailPanel>
      );
  }
}

// ── Page ─────────────────────────────────────────────────────

function Dashboard({ data }: { data: TodayInsightsResponseDto }) {
  // One panel at a time: clicking another card swaps it, clicking the open card closes it.
  const [open, setOpen] = useState<PanelKey | null>(null);
  const toggle = (key: PanelKey) => setOpen((cur) => (cur === key ? null : key));
  const close = () => setOpen(null);

  const overBudget = data.leftToSpend < 0;
  const monthStart = shortDate(`${data.date.slice(0, 8)}01`);

  return (
    <>
      <section className="ti-grid ti-grid--balances">
        <StatCard
          slot="month"
          label="Spent this month"
          value={formatCurrency(data.spentThisMonth)}
          sub={<span className="ti-card__sub">{monthStart} – {shortDate(data.date)}</span>}
          active={open === 'month'}
          onClick={() => toggle('month')}
        />
        <StatCard
          slot="today"
          label="Spent today"
          value={formatCurrency(data.todaySpending)}
          sub={<PaceLine today={data.todaySpending} average={data.dailyAverage30Days} />}
          active={open === 'today'}
          onClick={() => toggle('today')}
        />
        <StatCard
          slot="left"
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

      {open && TOP_PANELS.includes(open) && <PanelBody open={open} data={data} onClose={close} />}

      <section className="ti-grid ti-grid--balances">
        <StatCard
          slot="cash"
          label="Cash"
          value={formatCurrency(data.cashTotal)}
          active={open === 'cash'}
          onClick={() => toggle('cash')}
        />
        <StatCard
          slot="credit"
          label="Credit cards owed"
          value={formatCurrency(data.creditOwed)}
          tone={data.creditOwed > 0 ? 'neg' : undefined}
          active={open === 'credit'}
          onClick={() => toggle('credit')}
        />
        <StatCard
          slot="loans"
          label="Loans owed"
          value={formatCurrency(data.loanOwed)}
          tone={data.loanOwed > 0 ? 'neg' : undefined}
          active={open === 'loans'}
          onClick={() => toggle('loans')}
        />
      </section>

      {open && BOTTOM_PANELS.includes(open) && <PanelBody open={open} data={data} onClose={close} />}

      <MonthlySpendingCard data={data} />

      <MonthCategoriesCard data={data} />

      <ReviewCard today={data.date} />

      <section className="ti-panel ti-banks">
        <h2 className="ti-panel__title">Connected banks</h2>
        <BanksPanel items={data.items} />
        <div className="ti-panel__action"><ConnectBankButton label="Connect another bank" className="btn btn--secondary" /></div>
      </section>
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
