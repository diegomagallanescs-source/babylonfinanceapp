import { reviewErrorMessage, useSpendingReview } from '../../hooks/useSpendingReview';
import { formatCurrency, formatCurrencyWhole } from '../../utils/format';
import type { ReviewKind, SpendingReviewResponseDto } from '../../types/review';
import './ReviewPanel.css';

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
      <h4 className="rv-section__title">{title}</h4>
      <p className="rv-section__text">{text}</p>
    </section>
  );
}

function Quote({ who, text }: { who: string; text: string }) {
  if (!text) return null;
  return (
    <blockquote className="rv-quote">
      <span className="rv-quote__who">{who} would say</span>
      <p>“{text.replace(/^["“”]+|["“”]+$/g, '')}”</p>
    </blockquote>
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
            of {formatCurrencyWhole(r.budget)} {r.kind === 'week' ? 'weekly' : 'monthly'} budget
            {' · '}{r.chargeCount} {r.chargeCount === 1 ? 'charge' : 'charges'}
            {r.inProgress && ' · so far'}
          </span>
        </div>
      </div>

      {r.summary && <p className="rv-summary">{r.summary}</p>}
      <Section title="Okay or normal" tone="neutral" text={r.okay} />
      <Section title="Lifestyle creep or not needed" tone="neg" text={r.overspent} />
      <div className="rv-says">
        <Quote who="George Clason" text={r.clasonSays} />
        <Quote who="Graham Stephan" text={r.stephanSays} />
      </div>
      <p className="rv-fineprint">The two quotes are imagined in their style, not real quotes.</p>
    </div>
  );
}

/**
 * A small "AI review" control for one week or the month. Nothing runs until the button is pressed (each press is one
 * paid AI call). The finished review is kept by the parent so it can be hidden and shown again without another call.
 */
export function ReviewPanel({ kind, date, today, result, hidden, onResult, onToggleHidden }: {
  kind: ReviewKind;
  /** Any day inside the week or month to review (yyyy-MM-dd). */
  date: string;
  today: string;
  result: SpendingReviewResponseDto | undefined;
  hidden: boolean;
  onResult: (r: SpendingReviewResponseDto) => void;
  onToggleHidden: () => void;
}) {
  const review = useSpendingReview();
  const run = () => review.mutate({ kind, date, today }, { onSuccess: onResult });
  const noun = kind === 'week' ? 'week' : 'month';

  return (
    <div className="rv">
      <div className="rv-bar">
        {!result && (
          <button type="button" className="btn btn--secondary rv-btn" disabled={review.isPending} onClick={run}>
            {review.isPending ? 'Reviewing…' : `✦ AI review of this ${noun}`}
          </button>
        )}
        {result && (
          <>
            <button
              type="button"
              className="btn btn--secondary rv-btn"
              aria-expanded={!hidden}
              onClick={onToggleHidden}
            >
              {hidden ? `Show ${noun} review` : `Hide ${noun} review`}
            </button>
            <button type="button" className="btn btn--ghost rv-btn" disabled={review.isPending} onClick={run}>
              {review.isPending ? 'Reviewing…' : 'Redo'}
            </button>
          </>
        )}
        {!result && !review.isPending && <span className="rv-hint">One AI call, about a few cents.</span>}
      </div>

      {review.isError && <p className="ti-error" role="alert">{reviewErrorMessage(review.error)}</p>}
      {result && !hidden && <Result r={result} />}
    </div>
  );
}
