import { compass, formatBytes, formatValue, formatWhen, isOld, placeDay } from './format';

describe('formatValue', () => {
  it.each([
    ['temperature', -2.8, '-2,8\u00a0°C'],
    ['temperature', -0.04, '0,0\u00a0°C'],
    ['humidity', 81.6, '82\u00a0%'],
    ['snow_depth', 105.2, '105\u00a0cm'],
    ['snow_depth', 0, '0\u00a0cm'],
    ['wind_speed', 2.4, '9\u00a0km/h'],
    ['wind_direction', 270, '270°'],
    ['precipitation', 0.2, '0,2\u00a0mm'],
  ] as const)('%s %d is %s', (parameter, value, text) => {
    expect(formatValue(parameter, value)).toBe(text);
  });
});

describe('formatWhen', () => {
  const now = new Date('2026-12-25T08:00:00Z');

  it.each([
    ['2026-12-25T03:00:00Z', 'oggi 4:00'],
    // Midnight of the place, still the day before in UTC
    ['2026-12-24T23:00:00Z', 'oggi 0:00'],
    ['2026-12-24T22:00:00Z', 'ieri 23:00'],
    ['2026-12-23T03:00:00Z', '23 dic 4:00'],
    ['2026-12-25T23:30:00Z', 'domani 0:30'],
    ['2025-12-25T03:00:00Z', '25 dic 2025 4:00'],
  ])('%s is %s', (iso, text) => {
    expect(formatWhen(iso, now)).toBe(text);
  });

  it('counts the days across the new year', () => {
    expect(formatWhen('2026-12-31T20:00:00Z', new Date('2027-01-01T09:00:00Z'))).toBe('ieri 21:00');
  });

  it('uses the summer time', () => {
    expect(formatWhen('2026-07-01T12:00:00Z', new Date('2026-07-01T15:00:00Z'))).toBe('oggi 14:00');
  });

  it('knows yesterday when the clocks change', () => {
    // 25 October has 25 hours
    expect(formatWhen('2026-10-24T22:30:00Z', new Date('2026-10-26T00:00:00Z'))).toBe('ieri 0:30');
  });
});

describe('isOld', () => {
  const now = new Date('2026-12-25T08:00:00Z');

  it('is after six hours', () => {
    expect(isOld('2026-12-25T02:00:00Z', now)).toBe(false);
    expect(isOld('2026-12-25T01:59:00Z', now)).toBe(true);
  });
});

describe('compass', () => {
  it.each([
    [0, 'nord'],
    [22, 'nord'],
    [23, 'nord-est'],
    [180, 'sud'],
    [337, 'nord-ovest'],
    [338, 'nord'],
    [360, 'nord'],
  ])('%d degrees is %s', (degrees, name) => {
    expect(compass(degrees)).toBe(name);
  });
});

describe('placeDay', () => {
  it('is the day of the place, not of UTC', () => {
    expect(placeDay(new Date('2026-12-24T23:30:00Z'))).toBe('2026-12-25');
  });
});

describe('formatBytes', () => {
  it.each([
    [0, '0 kB'],
    [8_192, '8 kB'],
    [2_400_000, '2 MB'],
    [999_700_000, '1,0 GB'],
    [1_250_000_000, '1,3 GB'],
  ])('%s is %s', (bytes, text) => {
    expect(formatBytes(bytes).replaceAll('\u00a0', ' ')).toBe(text);
  });
});
