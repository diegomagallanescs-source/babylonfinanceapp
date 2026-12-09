import { useState } from 'react';
import { formatCurrency, formatCurrencyWhole } from '../../utils/format';
import type { MonthWeekDto, TodayInsightsResponseDto } from '../../types/plaid';
import type { SpendingReviewResponseDto } from '../../types/review';
import { monthLabel, weekLabel } from './dates';
import { totalOf } from './charges';
import { ReviewPanel } from './ReviewPanel';
import { TransactionList } from './TransactionList';

const WEEK_DETAIL_ID = 'ti-week-detail';

/** "$698.18 of $3,000" once the week has started; just the week's budget before that. */
function weekAmount(w: MonthWeekDto): string {
  if (w.state === 'Future') return `${formatCurrencyWhole(w.target)} budget`;
  return `${formatCurrency(w.spent)} of ${formatCurrencyWhole(w.target)}`;
}

/** How full the bar is: spent as a share of the week's own target, capped at 100%. */
function fillPercent(w: MonthWeekDto): number {
  if (w.target <= 0) return w.spent > 0 ? 100 : 0;
  return Math.min(100, (w.spent / w.target) * 100);
}

export function MonthlySpendingCard({ data }: { data: TodayInsightsResponseDto }) {
  const { monthWeeks: weeks } = data;
  const [selectedStart, setSelectedStart] = useState<string | null>(null);
  // Finished AI reviews, kept here so closing a week or hiding a review never costs another AI call.
  const [reviews, setReviews] = useState<Record<string, SpendingReviewResponseDto>>({});
  const [hiddenReviews, setHiddenReviews] = useState<Record<string, boolean>>({});
  const reviewProps = (key: string) => ({
    result: reviews[key],
    hidden: hiddenReviews[key] ?? false,
    onResult: (r: SpendingReviewResponseDto) => {
      setReviews((cur) => ({ ...cur, [key]: r }));
      setHiddenReviews((cur) => ({ ...cur, [key]: false }));
    },
    onToggleHidden: () => setHiddenReviews((cur) => ({ ...cur, [key]: !cur[key] })),
  });

  const gap = Math.abs(data.monthlyBudget - data.projectedMonthTotal);
  const good = data.onTrack;

  const selected = weeks.find((w) => w.startDate === selectedStart) ?? null;
  // Dates are yyyy-MM-dd, so plain string comparison orders them correctly.
  const selectedCharges = selected
    ? data.monthTransactions.filter((t) => t.date >= selected.startDate && t.date <= selected.endDate)
    : [];

  return (
    <section className="ti-panel ti-month" aria-label="Monthly spending">
      <header className="ti-month__header">
        <div className="ti-month__heading">
          <h2 className="ti-month__title">{monthLabel(data.date)}</h2>
          <span className="ti-month__total">{formatCurrency(data.spentThisMonth)}</span>
          <span className="ti-month__total-label">out of {formatCurrencyWhole(data.monthlyBudget)} spent</span>
        </div>
        <span className={`ti-status ${good ? 'ti-status--good' : 'ti-status--bad'}`}>
          {good ? 'On track' : 'Over pace'}
        </span>
      </header>

      <p className={`ti-month__projection ${good ? 'ti-pos' : 'ti-neg'}`}>
        On pace for {formatCurrency(data.projectedMonthTotal)} —{' '}
        {gap < 0.005
          ? `right on your ${formatCurrencyWhole(data.monthlyBudget)} budget`
          : `${formatCurrency(gap)} ${good ? 'under' : 'over'} your ${formatCurrencyWhole(data.monthlyBudget)} budget`}
      </p>

      <ul className="ti-weeks">
        {weeks.map((w) => {
          const label = weekLabel(w.startDate, w.endDate);
          const bars = (
            <>
              <span className="ti-week__label">{label}</span>
              <div className="ti-week__track">
                {/* Filled in proportion to this week's target; a week that hasn't started stays empty. */}
                {w.state !== 'Future' && (
                  <div
                    className={`ti-week__fill${w.spent > w.target ? ' ti-week__fill--over' : ''}`}
                    style={{ width: `${fillPercent(w)}%` }}
                  />
                )}
              </div>
              <span className="ti-week__amount">{weekAmount(w)}</span>
            </>
          );

          // A week that hasn't started has no charges to show, so it isn't clickable.
          if (w.state === 'Future') {
            return <li key={w.startDate}><div className="ti-week ti-week--future">{bars}</div></li>;
          }

          const isSelected = selectedStart === w.startDate;
          return (
            <li key={w.startDate}>
              <button
                type="button"
                className={`ti-week ti-week--clickable${isSelected ? ' ti-week--selected' : ''}`}
                aria-expanded={isSelected}
                aria-controls={WEEK_DETAIL_ID}
                aria-label={`${label}: ${weekAmount(w)}. Show charges`}
                onClick={() => setSelectedStart(isSelected ? null : w.startDate)}
              >
                {bars}
              </button>
            </li>
          );
        })}
      </ul>

      {selected && (
        <div id={WEEK_DETAIL_ID} className="ti-week-detail">
          <div className="ti-week-detail__header">
            <h3 className="ti-week-detail__title">
              {weekLabel(selected.startDate, selected.endDate)}
              <span className="ti-week-detail__count">
                {selectedCharges.length} {selectedCharges.length === 1 ? 'charge' : 'charges'}
              </span>
            </h3>
            <div className="ti-detail__right">
              <span className="ti-detail__total">{formatCurrency(totalOf(selectedCharges))}</span>
              <button type="button" className="btn btn--ghost" onClick={() => setSelectedStart(null)}>Close</button>
            </div>
          </div>
          <ReviewPanel kind="week" date={selected.startDate} today={data.date} {...reviewProps(`week:${selected.startDate}`)} />
          <TransactionList items={selectedCharges} empty="No charges this week." />
        </div>
      )}

      <ReviewPanel kind="month" date={data.date} today={data.date} {...reviewProps(`month:${data.date.slice(0, 7)}`)} />

      <p className="ti-month__note">
        Plan: {formatCurrencyWhole(weeks[0].target)} for the first week, then about{' '}
        {formatCurrencyWhole(weeks[1]?.target ?? 0)} a week. Bars fill toward each week's budget and turn red when a
        week goes over. Click a week to see its charges.
      </p>
    </section>
  );
}
