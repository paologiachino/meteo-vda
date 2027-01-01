import { station } from '../../core/fake-stations';
import { compareReadings, QUANTITIES, readQuantity } from './quantity';

const NOW = new Date('2026-12-25T08:00:00Z');
const AT = '2026-12-25T07:00:00Z';
const OLD = '2026-12-25T01:00:00Z';

describe('QUANTITIES', () => {
  it('has a sign for each, and none twice', () => {
    expect(QUANTITIES.every(({ sign }) => sign)).toBe(true);
    expect(new Set(QUANTITIES.map(({ sign }) => sign)).size).toBe(QUANTITIES.length);
  });
});

describe('readQuantity', () => {
  const full = station(1, {
    last: {
      temperature: { value: -2.8, at: AT },
      snow_depth: { value: 105.2, at: AT },
      wind_speed: { value: 2.4, at: AT },
      precipitation: { value: 0, at: AT },
    },
    precipitation: { total: 5.84, hours: 23 },
  });

  it.each([
    ['temperature', '-2,8', '-2,8\u00a0°C'],
    ['snow', '105', '105\u00a0cm'],
    ['precipitation', '5,8', '5,8\u00a0mm'],
    ['wind', '9', '9\u00a0km/h'],
  ] as const)('%s is %s on the marker', (quantity, short, text) => {
    expect(readQuantity(full, quantity, NOW)).toMatchObject({ short, text, at: AT, old: false });
  });

  it('is null where nothing was measured, and 0 where 0 was', () => {
    expect(QUANTITIES.map((q) => readQuantity(station(1), q.value, NOW))).toEqual([
      null,
      null,
      null,
      null,
    ]);
    const bare = station(1, { last: { snow_depth: { value: 0, at: AT } } });
    expect(readQuantity(bare, 'snow', NOW)?.short).toBe('0');
  });

  it('has no total of the precipitation when too few hours were measured', () => {
    const few = station(1, { last: { precipitation: { value: 3, at: AT } } });
    expect(readQuantity(few, 'precipitation', NOW)).toBeNull();
  });

  it('is grey when it is old, whatever the value', () => {
    const at = (iso: string, value: number) =>
      readQuantity(station(1, { last: { temperature: { value, at: iso } } }), 'temperature', NOW)!;
    expect(at(OLD, -20)).toMatchObject({ old: true, colour: at(OLD, 30).colour });
    expect(at(AT, -20).colour).not.toBe(at(AT, 30).colour);
  });
});

describe('compareReadings', () => {
  const make = (name: string, value: number, at = AT) =>
    readQuantity(
      station(1, {
        name,
        last: { temperature: { value, at }, wind_speed: { value, at } },
      }),
      'temperature',
      NOW,
    )!;
  const readings = [make('Zeta', 3), make('Alfa', 3), make('Vecchia', -9, OLD), make('Uno', 1)];
  const names = (quantity: 'temperature' | 'wind') =>
    [...readings].sort(compareReadings(quantity)).map((r) => r.station.name);

  it('puts the coldest first, equal values by name, old ones last', () => {
    expect(names('temperature')).toEqual(['Uno', 'Alfa', 'Zeta', 'Vecchia']);
  });

  it('puts the most first for the others', () => {
    expect(names('wind')).toEqual(['Alfa', 'Zeta', 'Uno', 'Vecchia']);
  });
});
