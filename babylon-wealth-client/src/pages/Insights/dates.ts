// "yyyy-MM-dd" strings are parsed by hand: new Date('2026-12-05') is UTC midnight and would show the
// previous day for anyone west of UTC.

function parts(iso: string): [number, number, number] {
  const [y, m, d] = iso.split('-').map(Number);
  return [y, m, d];
}

/** "2026-12-05" → "Dec 5" */
export function shortDate(iso: string): string {
  const [y, m, d] = parts(iso);
  return new Date(y, m - 1, d).toLocaleDateString('en-US', { month: 'short', day: 'numeric' });
}

/** "2026-12-05" → "Saturday, December 5" */
export function longDate(iso: string): string {
  const [y, m, d] = parts(iso);
  return new Date(y, m - 1, d).toLocaleDateString('en-US', {
    weekday: 'long', month: 'long', day: 'numeric',
  });
}

/** "2026-12-05" → "December 2026" */
export function monthLabel(iso: string): string {
  const [y, m] = parts(iso);
  return new Date(y, m - 1, 1).toLocaleDateString('en-US', { month: 'long', year: 'numeric' });
}

/** "2026-12-05" → "December" */
export function monthName(iso: string): string {
  const [y, m] = parts(iso);
  return new Date(y, m - 1, 1).toLocaleDateString('en-US', { month: 'long' });
}

/** ("2026-12-01", "2026-12-05") → "Dec 1–5" (weeks never cross a month boundary). */
export function weekLabel(startIso: string, endIso: string): string {
  const [y, m, s] = parts(startIso);
  const [, , e] = parts(endIso);
  const mon = new Date(y, m - 1, 1).toLocaleDateString('en-US', { month: 'short' });
  return s === e ? `${mon} ${s}` : `${mon} ${s}–${e}`;
}

// ── Review periods ───────────────────────────────────────────

function isoOf(d: Date): string {
  const mm = String(d.getMonth() + 1).padStart(2, '0');
  const dd = String(d.getDate()).padStart(2, '0');
  return `${d.getFullYear()}-${mm}-${dd}`;
}

export interface PeriodOption {
  label: string;
  /** A day inside the period (its first day), yyyy-MM-dd — what the review request needs. */
  date: string;
}

/**
 * The Today page's week containing a day: Sunday–Saturday, cut off at the month's first and last day
 * (so Dec 1–5 is "week one" and never reaches back into November).
 */
function weekSegment(day: Date): { start: Date; end: Date } {
  const sunday = new Date(day.getFullYear(), day.getMonth(), day.getDate() - day.getDay());
  const saturday = new Date(sunday.getFullYear(), sunday.getMonth(), sunday.getDate() + 6);
  const monthStart = new Date(day.getFullYear(), day.getMonth(), 1);
  const monthEnd = new Date(day.getFullYear(), day.getMonth() + 1, 0);
  return { start: sunday < monthStart ? monthStart : sunday, end: saturday > monthEnd ? monthEnd : saturday };
}

/**
 * The periods someone can ask for a review of, newest first: the last four weeks (the same weeks the Today page
 * shows, each judged against its own budget) or the last three months.
 */
export function reviewPeriods(kind: 'week' | 'month', todayIso: string): PeriodOption[] {
  const [y, m, d] = parts(todayIso);

  if (kind === 'week') {
    const options: PeriodOption[] = [];
    let day = new Date(y, m - 1, d);
    for (let i = 0; i < 4; i++) {
      const { start, end } = weekSegment(day);
      const startIso = isoOf(start);
      const range = `${shortDate(startIso)} – ${shortDate(isoOf(end))}`;
      options.push({ label: i === 0 ? `This week · ${range}` : range, date: startIso });
      day = new Date(start.getFullYear(), start.getMonth(), start.getDate() - 1); // the day before this week began
    }
    return options;
  }

  return [0, 1, 2].map((i) => {
    const first = new Date(y, m - 1 - i, 1);
    const iso = isoOf(first);
    return { label: i === 0 ? `${monthLabel(iso)} (so far)` : monthLabel(iso), date: iso };
  });
}
