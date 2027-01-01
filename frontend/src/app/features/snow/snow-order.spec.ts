import { station } from '../../core/fake-stations';
import { Station } from '../../core/stations.store';
import { formatChange, readOrder, SNOW_ORDERS, snowRows } from './snow-order';

const NOW = new Date('2026-12-25T08:00:00Z');
const parameters = [{ name: 'snow_depth' as const, at: '2026-12-25T07:00:00Z' }];

function snow(name: string, value: number, given: Partial<Station> = {}, at = parameters[0].at) {
  return station(1, { name, parameters, last: { snow_depth: { value, at } }, ...given });
}
const names = (stations: Station[], order: 'depth' | '24h' | '72h') =>
  snowRows(stations, order, NOW).rows.map((row) => row.station.name);

describe('snowRows', () => {
  const stations = [
    snow('Zeta', 50, { snowChange24: 2, snowChange72: -5 }),
    snow('Alfa', 50, { snowChange24: 2, snowChange72: null }),
    snow('Salto', 120, { snowChange24: 90, snowChange72: 90, snowLargestStep: 283 }),
    snow('Ignota', 200, { snowChange24: null, snowChange72: 1 }),
    snow('Calo', 0, { snowChange24: -8, snowChange72: 0 }),
  ];

  it('orders by depth, equal ones by name', () => {
    expect(names(stations, 'depth')).toEqual(['Ignota', 'Salto', 'Alfa', 'Zeta', 'Calo']);
  });

  it('orders by change: a jump of the sensor is not new snow, and "n.d." is last', () => {
    expect(names(stations, '24h')).toEqual(['Alfa', 'Zeta', 'Calo', 'Salto', 'Ignota']);
    expect(names(stations, '72h')).toEqual(['Ignota', 'Calo', 'Zeta', 'Salto', 'Alfa']);
  });

  it.each([
    [null, null],
    [10, null],
    [10.1, 10.1],
  ])('with a largest step of %s the jump is %s', (snowLargestStep, jump) => {
    expect(snowRows([snow('A', 5, { snowLargestStep })], 'depth', NOW).rows[0].jump).toBe(jump);
  });

  it('leaves out and counts what is not recent, not who never measures the snow', () => {
    const { rows, without } = snowRows(
      [
        snow('Senza neve', 0),
        snow('Vecchia', 80, {}, '2026-12-25T01:00:00Z'),
        station(2, { parameters }),
        station(3),
      ],
      'depth',
      NOW,
    );
    expect(rows.map((row) => row.depth)).toEqual([0]);
    expect(without).toBe(2);
  });
});

describe('formatChange', () => {
  it.each([
    [7.4, '+7'],
    [-17.6, '-18'],
    [0.4, '0'],
    [-0.4, '0'],
    [0, '0'],
    [null, 'n.d.'],
  ])('%s is %s', (change, text) => {
    expect(formatChange(change)).toBe(text);
  });
});

describe('readOrder', () => {
  it('comes back from the address, the depth when it does not exist', () => {
    expect(SNOW_ORDERS.map((o) => readOrder(o.address))).toEqual(SNOW_ORDERS.map((o) => o.value));
    expect(readOrder(undefined)).toBe('depth');
    expect(readOrder('nome')).toBe('depth');
  });
});
