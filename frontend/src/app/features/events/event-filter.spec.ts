import { event } from '../../core/fake-events';
import { EventType } from '../../core/meteo-api.types';
import {
  EventKind,
  eventRange,
  isOfKind,
  isOfSeason,
  readEventPeriod,
  readKind,
  readSeason,
} from './event-filter';

describe('the address', () => {
  it.each([
    [undefined, 'all'],
    ['nevicate', 'snow'],
    ['piogge', 'rain'],
    ['caldo', 'heat'],
    ['foehn', 'foehn'],
    ['grandine', 'all'],
  ])('type %s is %s', (address, kind) => {
    expect(readKind(address)).toBe(kind);
  });

  it.each([
    [undefined, '30d'],
    ['3m', '3m'],
    ['1a', '1y'],
    // As the address was before
    ['30g', '30d'],
    ['sempre', '30d'],
  ])('period %s is %s', (address, period) => {
    expect(readEventPeriod(address)).toBe(period);
  });
});

describe('the season', () => {
  it.each([
    [undefined, 'all'],
    ['inverno', 'winter'],
    ['autunno', 'autumn'],
    ['monsoni', 'all'],
  ])('%s is %s', (address, season) => {
    expect(readSeason(address)).toBe(season);
  });

  it.each([
    // Midnight of the place, not of UTC
    ['2026-11-30T22:59:00Z', 'autumn'],
    ['2026-11-30T23:00:00Z', 'winter'],
    ['2026-02-28T22:00:00Z', 'winter'],
    ['2026-02-28T23:00:00Z', 'spring'],
    ['2026-05-31T22:00:00Z', 'summer'],
    ['2026-08-31T22:00:00Z', 'autumn'],
  ] as const)('of an event that begins at %s is %s', (start, season) => {
    const seasons = ['winter', 'spring', 'summer', 'autumn'] as const;
    expect(seasons.filter((s) => isOfSeason(event({ start }), s))).toEqual([season]);
    expect(isOfSeason(event({ start }), 'all')).toBe(true);
  });
});

describe('isOfKind', () => {
  const types: EventType[] = ['snowfall', 'intense_rain', 'prolonged_rain', 'heat', 'foehn'];

  it.each<[EventKind, EventType[]]>([
    ['all', types],
    ['snow', ['snowfall']],
    ['rain', ['intense_rain', 'prolonged_rain']],
    ['heat', ['heat']],
    ['foehn', ['foehn']],
  ])('%s', (kind, expected) => {
    expect(types.filter((type) => isOfKind(event({ type }), kind))).toEqual(expected);
  });
});

describe('eventRange', () => {
  const now = new Date('2026-12-30T08:00:00Z');

  it.each([
    ['30d', '2026-11-30T08:00:00.000Z'],
    ['3m', '2026-09-29T08:00:00.000Z'],
    ['1y', '2025-12-30T08:00:00.000Z'],
  ] as const)('%s begins on %s and ends now', (period, from) => {
    expect(eventRange(period, now).from.toISOString()).toBe(from);
    expect(eventRange(period, now).to).toEqual(now);
  });
});
