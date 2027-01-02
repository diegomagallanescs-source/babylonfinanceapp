import { NEXT_SORT, type SortOrder } from './sortOrder';

/** Cycles default → highest first → lowest first. Hidden when there is nothing to reorder. */
export function SortButton({ count, order, defaultLabel, onChange }: {
  count: number;
  order: SortOrder;
  /** What the unsorted order is called, e.g. "By bank". */
  defaultLabel: string;
  onChange: (next: SortOrder) => void;
}) {
  if (count < 2) return null;
  const labels: Record<SortOrder, string> = { default: defaultLabel, high: 'Highest first', low: 'Lowest first' };
  const next = NEXT_SORT[order];
  return (
    <button type="button" className="btn btn--ghost" onClick={() => onChange(next)} title={`Switch to: ${labels[next]}`}>
      Sort: {labels[order]}
    </button>
  );
}
