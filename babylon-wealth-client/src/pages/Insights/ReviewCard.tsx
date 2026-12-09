import { useMemo, useState } from 'react';
import { reviewErrorMessage, useSpendingReview } from '../../hooks/useSpendingReview';
import { formatCurrency } from '../../utils/format';
import type { ReviewKind, ReviewedChargeDto, SpendingReviewResponseDto } from '../../types/review';
import { reviewPeriods, shortDate } from './dates';
import './ReviewCard.css';

function Group({ title, tone, items }: { title: string; tone: 'pos' | 'neutral' | 'neg'; items: ReviewedChargeDto[] }) {
  if (items.length === 0) return null;
  return (
    <section className={`rv-group rv-group--${tone}`}>
      <h3 className="rv-group__title">{title}</h3>
      <ul className="rv-list">
        {items.map((c) => (
          <li key={`${c.date}-${c.merchant}-${c.amount}`} className="rv-item">
            <div className="rv-item__top">
              <span className="rv-item__merchant">{c.merchant}</span>
              <span className="rv-item__amount">{formatCurrency(c.amount)}</span>
            </div>
            <div className="rv-item__meta">{shortDate(c.date)} · {c.category}</div>
            {c.comment && <p className="rv-item__comment">{c.comment}</p>}
          </li>
        ))}
      </ul>
    </section>
  );
}

function Result({ r }: { r: SpendingReviewResponseDto }) {
  const empty = r.liked.length + r.normal.length + r.overspent.length === 0;
  return (
    <div className="rv-result" aria-live="polite">
      <div className="rv-result__summary">
        <span className="rv-result__total">{formatCurrency(r.totalSpent)}</span>
        <span className="rv-result__sub">
          across {r.chargeCount} {r.chargeCount === 1 ? 'charge' : 'charges'}
          {' · '}{shortDate(r.start)} – {shortDate(r.end)}
          {r.inProgress && ' · still in progress'}
        </span>
      </div>

      {r.verdict && <p className="rv-verdict">{r.verdict}</p>}

      <Group title="Liked" tone="pos" items={r.liked} />
      <Group title="Normal" tone="neutral" items={r.normal} />
      <Group title="Overspent or not needed" tone="neg" items={r.overspent} />
      {empty && r.chargeCount > 0 && <p className="ti-empty">No individual purchases were singled out.</p>}

      {r.tip && (
        <div className="rv-tip">
          <span className="rv-tip__label">Do better next time</span>
          <p>{r.tip}</p>
        </div>
      )}
    </div>
  );
}

/**
 * Manual AI review of a week or month. Nothing runs until the button is pressed (each press is one paid AI call),
 * and the result stays on screen until a different period is chosen.
 */
export function ReviewCard({ today }: { today: string }) {
  const [kind, setKind] = useState<ReviewKind>('week');
  const [index, setIndex] = useState(0);
  const review = useSpendingReview();

  const periods = useMemo(() => reviewPeriods(kind, today), [kind, today]);
  const period = periods[Math.min(index, periods.length - 1)];

  const chooseKind = (next: ReviewKind) => {
    if (next === kind) return;
    setKind(next);
    setIndex(0);
    review.reset();
  };

  const choosePeriod = (next: number) => {
    setIndex(next);
    review.reset();
  };

  return (
    <section className="ti-panel ti-review" aria-label="AI review">
      <header className="rv-header">
        <h2 className="ti-panel__title">AI review</h2>
        <p className="rv-intro">A blunt, frugal second opinion, in the spirit of Arkad and Graham Stephan.</p>
      </header>

      <div className="rv-controls">
        <div className="rv-toggle" role="group" aria-label="Review a week or a month">
          {(['week', 'month'] as const).map((k) => (
            <button
              key={k}
              type="button"
              className={`rv-toggle__btn${kind === k ? ' rv-toggle__btn--on' : ''}`}
              aria-pressed={kind === k}
              onClick={() => chooseKind(k)}
            >
              {k === 'week' ? 'Week' : 'Month'}
            </button>
          ))}
        </div>

        <label className="rv-select">
          <span className="rv-select__label">Period</span>
          <select value={index} onChange={(e) => choosePeriod(Number(e.target.value))} disabled={review.isPending}>
            {periods.map((p, i) => <option key={p.date} value={i}>{p.label}</option>)}
          </select>
        </label>

        <button
          type="button"
          className="btn btn--primary rv-go"
          disabled={review.isPending}
          onClick={() => review.mutate({ kind, date: period.date, today })}
        >
          {review.isPending ? 'Reviewing…' : `Review this ${kind}`}
        </button>
      </div>

      <p className="rv-note">
        Each review is one AI call and costs a few cents. Only merchant, date, category and amount are sent. No account details.
      </p>

      {review.isError && <p className="ti-error" role="alert">{reviewErrorMessage(review.error)}</p>}
      {review.data && <Result r={review.data} />}
    </section>
  );
}
