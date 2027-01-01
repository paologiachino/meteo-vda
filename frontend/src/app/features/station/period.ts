import { placeDay } from '../../shared/format';

export type Period = '24h' | '7d' | '30d' | '1y';

/** As the page offers them, and as the address writes them. */
export const PERIODS: readonly { value: Period; label: string; address: string }[] = [
  { value: '24h', label: '24 ore', address: '24h' },
  { value: '7d', label: '7 giorni', address: '' },
  { value: '30d', label: '30 giorni', address: '30g' },
  { value: '1y', label: 'Un anno', address: '1a' },
];

export interface Range {
  from: Date;
  to: Date;
  step: 'hour' | 'day';
}

const HOUR = 3_600_000;
const DAY = 24 * HOUR;

/** What the address asks for; what does not exist is a week. */
export function readPeriod(address: string | undefined): Period {
  return PERIODS.find((p) => p.address === address)?.value ?? '7d';
}

/** Until now: by hour, but for the year, which is of 365 whole days of the place, today included. */
export function range(period: Period, now: Date): Range {
  const ago = (time: number) => new Date(now.getTime() - time);
  switch (period) {
    case '24h':
      return { from: ago(DAY), to: now, step: 'hour' };
    case '7d':
      return { from: ago(7 * DAY), to: now, step: 'hour' };
    case '30d':
      return { from: ago(30 * DAY), to: now, step: 'hour' };
    case '1y':
      return { from: midnight(placeDay(ago(364 * DAY))), to: now, step: 'day' };
  }
}

/** The instant a day begins in the place: two hours before UTC in summer, one in winter. */
function midnight(day: string): Date {
  const summer = new Date(Date.parse(day) - 2 * HOUR);
  return placeDay(summer) === day ? summer : new Date(summer.getTime() + HOUR);
}
