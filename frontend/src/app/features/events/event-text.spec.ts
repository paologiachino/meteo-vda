import { event, eventStation } from '../../core/fake-events';
import { EventAmount, NaturalEvent } from '../../core/meteo-api.types';
import { amountText, eventSummary, eventTitle, eventWhen } from './event-text';

const now = new Date('2026-12-30T08:00:00Z');
/** The spaces before the units do not break. */
const plain = (text: string) => text.replaceAll('\u00a0', ' ');
const others = (count: number, amounts: Partial<Record<EventAmount['name'], number>>) =>
  Array.from({ length: count }, (_, i) => eventStation(100 + i, amounts));

describe('eventTitle and eventSummary', () => {
  const rows: [string, string, Partial<NaturalEvent>][] = [
    [
      'Nevicata',
      'Fino a +34 cm (Lago Goillet) · 9 stazioni',
      {
        stations: [
          eventStation(1, { snow_rise: 34 }, { name: 'Lago Goillet' }),
          ...others(8, { snow_rise: 12 }),
        ],
      },
    ],
    [
      'Pioggia intensa',
      '31 mm in 3 ore (Valnontey) · una sola stazione, da verificare',
      {
        type: 'intense_rain',
        stations: [
          eventStation(
            1,
            { rain_total: 40, rain_1_hour: 16.2, rain_3_hours: 31 },
            { name: 'Valnontey' },
          ),
        ],
      },
    ],
    [
      'Pioggia intensa',
      "18 mm in un'ora (Valnontey) · una sola stazione, da verificare · può essere neve",
      {
        type: 'intense_rain',
        stations: [
          eventStation(
            1,
            { rain_total: 18, rain_1_hour: 18, rain_3_hours: 18 },
            { name: 'Valnontey', may_be_snow: true },
          ),
        ],
      },
    ],
    [
      'Pioggia prolungata',
      '84,5 mm (Valnontey) · 4 stazioni',
      {
        type: 'prolonged_rain',
        stations: [
          eventStation(1, { rain_total: 84.5 }, { name: 'Valnontey' }),
          ...others(3, { rain_total: 60 }),
        ],
      },
    ],
    [
      'Caldo fuori stagione · sotto 1000 m',
      'Fino a 34,2 °C (Aosta) · 6 stazioni · con foehn',
      {
        type: 'heat',
        elevation_band: 'low',
        with_foehn: true,
        stations: [
          eventStation(1, { highest_temperature: 34.2 }, { name: 'Aosta' }),
          ...others(5, { highest_temperature: 33 }),
        ],
      },
    ],
    [
      'Foehn',
      'Fino a +6,6 °C (La Grande Tête) · 2 stazioni',
      {
        type: 'foehn',
        stations: [
          eventStation(1, { temperature_rise: 6.6 }, { name: 'La Grande Tête' }),
          ...others(1, { temperature_rise: 5 }),
        ],
      },
    ],
    [
      'Foehn possibile',
      'Fino a +6,6 °C (La Grande Tête) · una sola stazione',
      {
        type: 'foehn',
        confirmed: false,
        stations: [eventStation(1, { temperature_rise: 6.6 }, { name: 'La Grande Tête' })],
      },
    ],
  ];

  it.each(rows)('%s: %s', (title, summary, given) => {
    expect(plain(eventTitle(event(given)))).toBe(title);
    expect(plain(eventSummary(event(given)))).toBe(summary);
  });

  it('names the band of the heat', () => {
    const title = (elevation_band: NaturalEvent['elevation_band']) =>
      plain(eventTitle(event({ type: 'heat', elevation_band })));
    expect(title('middle')).toBe('Caldo fuori stagione · tra 1000 e 2000 m');
    expect(title('high')).toBe('Caldo fuori stagione · sopra 2000 m');
  });

  it('adds up the snow of two moments at a station, as the page of the event', () => {
    const stations = [
      eventStation(1, { snow_rise: 30 }),
      eventStation(2, { snow_rise: 20 }),
      eventStation(2, { snow_rise: 15 }),
    ];
    expect(plain(eventSummary(event({ stations })))).toBe(
      'Fino a +35 cm (Stazione 2) · 2 stazioni',
    );
  });

  it('gives the heaviest rain, which can be of a station with less in all', () => {
    const stations = [
      eventStation(1, { rain_total: 60, rain_1_hour: 15, rain_3_hours: 32 }),
      eventStation(2, { rain_total: 45, rain_1_hour: 20, rain_3_hours: 41.5 }),
    ];
    expect(plain(eventSummary(event({ type: 'intense_rain', stations })))).toBe(
      '41,5 mm in 3 ore (Stazione 2) · 2 stazioni',
    );
  });

  it('counts once a station that saw it twice', () => {
    const stations = [eventStation(1, { rain_total: 60 }), eventStation(1, { rain_total: 52 })];
    expect(eventSummary(event({ type: 'prolonged_rain', stations }))).toContain(
      'una sola stazione',
    );
  });
});

describe('eventWhen', () => {
  const heat = { type: 'heat' } as const;

  it.each<[string, Partial<NaturalEvent>]>([
    ['dal 28 dic 14:00', { start: '2026-12-28T13:00:00Z', ongoing: true }],
    ["dall'11 dic 2025 0:00", { start: '2025-12-10T23:00:00Z', ongoing: true }],
    ["dall'8 dic 0:00", { start: '2026-12-07T23:00:00Z', ongoing: true }],
    ['23 dic 22:00 - 24 dic 2:00', {}],
    ['12 ago 17:00-19:00', { start: '2026-08-12T15:00:00Z', end: '2026-08-12T17:00:00Z' }],
    ['12 ago 17:00', { start: '2026-08-12T15:00:00Z', end: '2026-08-12T15:00:00Z' }],
    [
      '31 dic 2025 23:00 - 1 gen 2:00',
      { start: '2025-12-31T22:00:00Z', end: '2026-01-01T01:00:00Z' },
    ],
    ['12 ago 2025 17:00-19:00', { start: '2025-08-12T15:00:00Z', end: '2025-08-12T17:00:00Z' }],
    ['10-12 lug', { ...heat, start: '2026-07-09T22:00:00Z', end: '2026-07-12T22:00:00Z' }],
    ['30 giu - 2 lug', { ...heat, start: '2026-06-29T22:00:00Z', end: '2026-07-02T22:00:00Z' }],
    ['10-12 lug 2025', { ...heat, start: '2025-07-09T22:00:00Z', end: '2025-07-12T22:00:00Z' }],
    [
      '30 dic 2025 - 2 gen',
      { ...heat, start: '2025-12-29T23:00:00Z', end: '2026-01-02T23:00:00Z' },
    ],
    // The day the clocks change has 25 hours
    ['23-25 ott', { ...heat, start: '2026-10-22T22:00:00Z', end: '2026-10-25T23:00:00Z' }],
    // A station can be hot on one of the days of the event
    ['11 lug', { ...heat, start: '2026-07-10T22:00:00Z', end: '2026-07-11T22:00:00Z' }],
    ['11 lug 2025', { ...heat, start: '2025-07-10T22:00:00Z', end: '2025-07-11T22:00:00Z' }],
    ['dal 28 dic', { ...heat, start: '2026-12-27T23:00:00Z', ongoing: true }],
  ])('%s', (text, given) => {
    expect(eventWhen(event(given), now)).toBe(text);
  });
});

describe('amountText', () => {
  it.each<[EventAmount['name'], number, string]>([
    ['snow_rise', 14.4, 'Neve +14 cm'],
    ['snow_depth', 112.5, 'Al suolo 113 cm'],
    ['rain_total', 84.5, 'Totale 84,5 mm'],
    ['rain_1_hour', 18, "In un'ora 18 mm"],
    ['rain_3_hours', 31, 'In 3 ore 31 mm'],
    ['rain_24_hours', 52, 'In 24 ore 52 mm'],
    ['rain_72_hours', 90, 'In 72 ore 90 mm'],
    ['highest_temperature', 34, 'Massima 34,0 °C'],
    ['temperature_rise', 6.6, 'Aumento +6,6 °C'],
    ['lowest_humidity', 39.7, 'Umidità minima 40 %'],
    ['strongest_wind', 9.5, 'Vento massimo 34 km/h'],
    ['wind_direction', 244, 'Vento da sud-ovest'],
  ])('%s', (name, value, text) => {
    expect(plain(amountText({ name, value, unit: '', at: '' }))).toBe(text);
  });
});
