import { useState } from 'react';
import { formatCurrency } from '../../utils/format';
import type { TodayInsightsResponseDto } from '../../types/plaid';
import { monthName } from './dates';
import { SortButton } from './SortButton';
import { sortByAmount, useSavedSort } from './sortOrder';
import { TransactionList } from './TransactionList';

/** Where this month's money went, by category. Click a category to see the charges inside it. */
export function MonthCategoriesCard({ data }: { data: TodayInsightsResponseDto }) {
  const [openCategory, setOpenCategory] = useState<string | null>(null);
  // One choice for every category, remembered between visits.
  const [sort, setSort] = useSavedSort('babylon_category_sort');

  const categories = data.monthCategories;
  const maxShare = Math.max(...categories.map((c) => c.share), 0.0001);

  return (
    <section className="ti-panel ti-cats">
      <h2 className="ti-panel__title">Where {monthName(data.date)}'s spending went</h2>

      {categories.length === 0 ? (
        <p className="ti-empty">No spending yet this month.</p>
      ) : (
        <ul className="ti-cat-list">
          {categories.map((c) => {
            const isOpen = openCategory === c.category;
            // Same list the month card uses, filtered by label — so the rows always add up to the category total.
            const charges = data.monthTransactions.filter((t) => t.category === c.category);
            const panelId = `ti-cat-${c.category.replace(/\W+/g, '-').toLowerCase()}`;

            return (
              <li key={c.category} className="ti-cat">
                <button
                  type="button"
                  className={`ti-cat__btn${isOpen ? ' ti-cat__btn--open' : ''}`}
                  aria-expanded={isOpen}
                  aria-controls={panelId}
                  onClick={() => setOpenCategory(isOpen ? null : c.category)}
                >
                  <div className="ti-cat__row">
                    <span>
                      <span className="ti-cat__chevron" aria-hidden="true">{isOpen ? '▾' : '▸'}</span>
                      {c.category}
                    </span>
                    <span>{formatCurrency(c.total)} · {(c.share * 100).toFixed(0)}%</span>
                  </div>
                  <div className="ti-cat__bar">
                    <div className="ti-cat__fill" style={{ width: `${(c.share / maxShare) * 100}%` }} />
                  </div>
                </button>

                {isOpen && (
                  <div id={panelId} className="ti-cat__detail">
                    <div className="ti-cat__sort">
                      <SortButton count={charges.length} order={sort} defaultLabel="Newest first" onChange={setSort} />
                    </div>
                    {/* The key starts a re-sorted list back at the top instead of wherever it was scrolled to. */}
                    <TransactionList
                      key={sort}
                      items={sortByAmount(charges, (t) => t.amount, sort)}
                      empty="No charges in this category."
                    />
                  </div>
                )}
              </li>
            );
          })}
        </ul>
      )}
    </section>
  );
}
