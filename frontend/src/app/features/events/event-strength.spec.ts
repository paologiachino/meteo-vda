import { event, eventStation } from '../../core/fake-events';
import { STRENGTH, stepOf, strengths, stepLabels } from './event-strength';

const plain = (text: string) => text.replaceAll('\u00a0', ' ');

describe('strengths', () => {
  it('adds up the snow of two moments at a station', () => {
    const stations = [
      eventStation(1, { snow_rise: 20 }),
      eventStation(2, { snow_rise: 12 }),
      eventStation(1, { snow_rise: 15 }),
    ];
    expect([...strengths(event({ stations }))]).toEqual([
      [1, 35],
      [2, 12],
    ]);
  });

  it('has the most of two moments for an intense rain, heat and foehn', () => {
    const heat = [
      eventStation(1, { above_normal: 6, highest_temperature: 33 }),
      eventStation(1, { above_normal: 8.5, highest_temperature: 31 }),
    ];
    expect(strengths(event({ type: 'heat', stations: heat })).get(1)).toBe(8.5);
    const rain = [eventStation(1, { rain_total: 60, rain_1_hour: 16, rain_3_hours: 31 })];
    expect(strengths(event({ type: 'intense_rain', stations: rain })).get(1)).toBe(31);
  });
});

describe('STRENGTH', () => {
  it.each([
    ['snowfall', 28.4, '+28 cm', '+28'],
    ['intense_rain', 31.5, '31,5 mm', '32'],
    ['prolonged_rain', 84, '84 mm', '84'],
    ['heat', 8.4, '+8,4 °C', '+8°'],
    ['foehn', 6.6, '+6,6 °C', '+7°'],
  ] as const)('%s', (type, value, text, short) => {
    expect(plain(STRENGTH[type].text(value))).toBe(text);
    expect(STRENGTH[type].short(value)).toBe(short);
  });

  it('is darker from each step on', () => {
    expect([10, 20, 30, 39.9, 40, 90].map((value) => stepOf('snowfall', value))).toEqual([
      0, 1, 2, 2, 3, 3,
    ]);
    expect(stepLabels('snowfall').map(plain)).toEqual([
      'meno di 20 cm',
      '20-30 cm',
      '30-40 cm',
      '40 cm e oltre',
    ]);
    expect(stepLabels('heat').map(plain)).toEqual([
      'meno di 6 °C',
      '6-8 °C',
      '8-10 °C',
      '10 °C e oltre',
    ]);
  });
});
