import { PERIODS, range, readPeriod } from './period';

describe('range', () => {
  const now = new Date('2026-12-25T08:20:00Z');

  it.each([
    ['24h', '2026-12-24T08:20:00.000Z', 'hour'],
    ['7d', '2026-12-18T08:20:00.000Z', 'hour'],
    ['30d', '2026-11-25T08:20:00.000Z', 'hour'],
    ['1y', '2025-12-25T23:00:00.000Z', 'day'],
  ] as const)('%s begins at %s, by %s', (period, from, step) => {
    const result = range(period, now);
    expect(result.from.toISOString()).toBe(from);
    expect(result).toMatchObject({ to: now, step });
  });

  it('begins the year at midnight in summer too', () => {
    expect(range('1y', new Date('2026-07-10T12:00:00Z')).from.toISOString()).toBe(
      '2025-07-10T22:00:00.000Z',
    );
  });
});

describe('readPeriod', () => {
  it('comes back from the address, a week when it does not exist', () => {
    expect(PERIODS.map((p) => readPeriod(p.address))).toEqual(PERIODS.map((p) => p.value));
    expect(readPeriod(undefined)).toBe('7d');
    expect(readPeriod('secolo')).toBe('7d');
  });
});
