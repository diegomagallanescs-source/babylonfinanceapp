import { PageInfoTooltip } from '../../components/PageInfoTooltip';
import { useSpendingHistory } from '../../hooks/useSpendingHistory';
import { useTodayInsights } from '../../hooks/usePlaid';
import { formatCurrency, formatCurrencyWhole } from '../../utils/format';
import type { CategoryAmountDto, MonthlySpendingSummaryDto } from '../../types/history';
import './HistoryPage.css';

function monthName(year: number, month: number): string {
  return new Date(year, month - 1, 1).toLocaleDateString('en-US', { month: 'long' });
}

/** One small chart: a bar per category, scaled to the biggest, with its amount and share of the month. */
function CategoryBars({ categories }: { categories: CategoryAmountDto[] }) {
  if (categories.length === 0) return <p className="hist-empty">No spending this month.</p>;
  const max = Math.max(...categories.map((c) => c.amount), 0.0001);

  return (
    <ul className="hist-cats">
      {categories.map((c) => (
        <li key={c.category} className="hist-cat">
          <div className="hist-cat__row">
            <span className="hist-cat__name">{c.category}</span>
            <span className="hist-cat__amount">
              {formatCurrency(c.amount)} <span className="hist-cat__share">· {(c.share * 100).toFixed(0)}%</span>
            </span>
          </div>
          <div className="hist-cat__bar">
            <div className="hist-cat__fill" style={{ width: `${(c.amount / max) * 100}%` }} />
          </div>
        </li>
      ))}
    </ul>
  );
}

function BudgetPill({ total, budget }: { total: number; budget: number }) {
  const diff = budget - total;
  const under = diff >= 0;
  return (
    <span className={`hist-pill ${under ? 'hist-pill--good' : 'hist-pill--bad'}`}>
      {formatCurrency(Math.abs(diff))} {under ? 'under' : 'over'} budget
    </span>
  );
}

function MonthCard({ month }: { month: MonthlySpendingSummaryDto }) {
  return (
    <article className="hist-card" aria-label={`${monthName(month.year, month.month)} ${month.year}`}>
      <header className="hist-card__header">
        <div>
          <h3 className="hist-card__title">{monthName(month.year, month.month)}</h3>
          <div className="hist-card__total">{formatCurrency(month.totalSpent)}</div>
          <div className="hist-card__sub">spent · budget {formatCurrencyWhole(month.monthlyBudget)}</div>
        </div>
        <BudgetPill total={month.totalSpent} budget={month.monthlyBudget} />
      </header>
      <CategoryBars categories={month.categories} />
    </article>
  );
}

/** The month that hasn't ended yet. Live from the Today data, not saved — it is saved automatically after the month ends. */
function InProgressCard() {
  const { data } = useTodayInsights();
  if (!data?.hasLinkedItems) return null;

  const [y, m] = data.date.split('-').map(Number);
  const categories: CategoryAmountDto[] = data.monthCategories.map((c) => ({
    category: c.category, amount: c.total, share: c.share,
  }));

  return (
    <article className="hist-card hist-card--live" aria-label={`${monthName(y, m)} in progress`}>
      <header className="hist-card__header">
        <div>
          <h3 className="hist-card__title">{monthName(y, m)} {y}</h3>
          <div className="hist-card__total">{formatCurrency(data.spentThisMonth)}</div>
          <div className="hist-card__sub">so far · budget {formatCurrencyWhole(data.monthlyBudget)}</div>
        </div>
        <span className="hist-pill hist-pill--live">In progress</span>
      </header>
      <CategoryBars categories={categories} />
      <p className="hist-card__note">Saved here automatically after the month ends.</p>
    </article>
  );
}

export function HistoryPage() {
  const { data: months = [], isLoading, isError } = useSpendingHistory();
  const { data: today } = useTodayInsights();

  // Group the saved months by year, newest first (the server already sorts them that way).
  const years = [...new Set(months.map((m) => m.year))];

  const firstSaveHint = (() => {
    if (!today) return null;
    const [y, m] = today.date.split('-').map(Number);
    const next = new Date(y, m, 2); // the 2nd of next month: when this month gets saved
    return `${monthName(y, m)} will be saved on ${next.toLocaleDateString('en-US', { month: 'long', day: 'numeric' })}.`;
  })();

  return (
    <div className="hist-page">
      <header className="hist-header">
        <h1 className="hist-title">
          History
          <PageInfoTooltip content="Each month is saved automatically on the 2nd of the next month: the month's total and how much went to each category — not the individual transactions. Transfers and credit-card payments are left out, same as the Today tab." />
        </h1>
        <div className="hist-subtitle">How much you spent each month, and where it went.</div>
      </header>

      {isLoading && <p className="hist-empty">Loading history…</p>}
      {isError && <p className="hist-error">Couldn't load history. Is the API running?</p>}

      <section className="hist-grid" aria-label="This month">
        <InProgressCard />
      </section>

      {!isLoading && !isError && months.length === 0 && (
        <section className="hist-hero">
          <h2>Nothing saved yet</h2>
          <p>
            Each finished month is saved here automatically, with its total and a chart of where the money went.
            {firstSaveHint && <> {firstSaveHint}</>}
          </p>
        </section>
      )}

      {years.map((year) => {
        const inYear = months.filter((m) => m.year === year);
        const yearTotal = inYear.reduce((sum, m) => sum + m.totalSpent, 0);
        return (
          <section key={year} className="hist-year" aria-label={String(year)}>
            <header className="hist-year__header">
              <h2 className="hist-year__title">{year}</h2>
              <span className="hist-year__total">
                {formatCurrency(yearTotal)} across {inYear.length} {inYear.length === 1 ? 'month' : 'months'}
              </span>
            </header>
            <div className="hist-grid">
              {inYear.map((m) => <MonthCard key={m.id} month={m} />)}
            </div>
          </section>
        );
      })}
    </div>
  );
}
