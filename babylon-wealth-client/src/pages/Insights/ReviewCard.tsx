import { useMemo, useState } from 'react';
import { reviewErrorMessage, useSpendingReview } from '../../hooks/useSpendingReview';
import { formatCurrency, formatCurrencyWhole } from '../../utils/format';
import type { ReviewKind, SpendingReviewResponseDto } from '../../types/review';
import { reviewPeriods, shortDate } from './dates';
import './ReviewCard.css';

/** Green when spending fits the budget, gold when it's close, red when it's well over. */
function scoreTone(score: number): 'good' | 'ok' | 'bad' {
  if (score >= 8) return 'good';
  if (score >= 5) return 'ok';
  return 'bad';
}

function Section({ title, tone, text }: { title: string; tone: 'neutral' | 'neg'; text: string }) {
  if (!text) return null;
  return (
    <section className={`rv-section rv-section--${tone}`}>
      <h3 className="rv-section__title">{title}</h3>
      <p className="rv-section__text">{text}</p>
    </section>
  );
}

function Result({ r }: { r: SpendingReviewResponseDto }) {
  return (
    <div className="rv-result" aria-live="polite">
      <div className="rv-score-row">
        {r.score !== null && (
          <div className={`rv-score rv-score--${scoreTone(r.score)}`} aria-label={`Score ${r.score} out of 10`}>
            <span className="rv-score__num">{r.score}</span>
            <span className="rv-score__of">/ 10</span>
          </div>
        )}
        <div className="rv-score-row__text">
          <span className="rv-result__total">{formatCurrency(r.totalSpent)}</span>
          <span className="rv-result__sub">
            of your {formatCurrencyWhole(r.budget)} {r.kind === 'week' ? 'week' : 'monthly'} budget
            {' · '}{r.chargeCount} {r.chargeCount === 1 ? 'charge' : 'charges'}
          </span>
          <span className="rv-result__sub">
            {shortDate(r.start)} – {shortDate(r.end)}{r.inProgress && ' · still in progress'}
          </span>
        </div>
      </div>

      {r.summary && <p className="rv-summary">{r.summary}</p>}

      <Section title="Okay or normal" tone="neutral" text={r.okay} />
      <Section title="Over budget or not needed" tone="neg" text={r.overspent} />

      {(r.clasonSays || r.stephanSays) && (
        <div className="rv-says">
          {r.clasonSays && (
            <blockquote className="rv-quote">
              <span className="rv-quote__who">George Clason would say</span>
              <p>{r.clasonSays}</p>
            </blockquote>
          )}
          {r.stephanSays && (
            <blockquote className="rv-quote">
              <span className="rv-quote__who">Graham Stephan would say</span>
              <p>{r.stephanSays}</p>
            </blockquote>
          )}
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
        <p className="rv-intro">
          A score for how you did against your budget, then a blunt, frugal take in the spirit of George Clason and Graham Stephan.
        </p>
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
        The two closing lines are imagined in their style, not real quotes.
      </p>

      {review.isError && <p className="ti-error" role="alert">{reviewErrorMessage(review.error)}</p>}
      {review.data && <Result r={review.data} />}
    </section>
  );
}
