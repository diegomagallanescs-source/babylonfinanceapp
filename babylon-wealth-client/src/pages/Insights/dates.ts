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
