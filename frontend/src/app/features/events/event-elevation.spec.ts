import { event, eventStation } from '../../core/fake-events';
import { NaturalEvent } from '../../core/meteo-api.types';
import { byElevation } from './event-elevation';

/** "slice: value (range) stations", with plain spaces. */
const rows = (given: Partial<NaturalEvent>) =>
  byElevation(event(given)).map(({ elevation, value, range, stations }) =>
    `${elevation}: ${value}${range ? ` (${range})` : ''} ${stations}`.replaceAll('\u00a0', ' '),
  );
const snow = (id: number, elevation_m: number | null, snow_rise: number) =>
  eventStation(id, { snow_rise }, { elevation_m });

describe('byElevation', () => {
  it('has the middle value of each 500 metres, the highest first', () => {
    expect(
      rows({
        stations: [
          snow(1, 2541, 52),
          snow(2, 1720, 60),
          // A sensor that jumped does not move the others
          snow(3, 1650, 14),
          snow(4, 1500, 18),
          snow(5, 330, 11),
        ],
      }),
    ).toEqual([
      '2500-3000 m: +52 cm 1 stazione',
      '1500-2000 m: +18 cm (da +14 a +60 cm) 3 stazioni',
      'Sotto 500 m: +11 cm 1 stazione',
    ]);
  });

  it('is between the two middle ones when they are even', () => {
    expect(rows({ stations: [snow(1, 1100, 20), snow(2, 1200, 31)] })).toEqual([
      '1000-1500 m: +26 cm (da +20 a +31 cm) 2 stazioni',
    ]);
  });

  it('adds up what fell at a station in two moments', () => {
    expect(rows({ stations: [snow(1, 1100, 20), snow(1, 1100, 15)] })).toEqual([
      '1000-1500 m: +35 cm 1 stazione',
    ]);
  });

  it('has the highest temperature of the stations in a heat', () => {
    const hot = (id: number, elevation_m: number, highest_temperature: number) =>
      eventStation(id, { highest_temperature }, { elevation_m });
    expect(rows({ type: 'heat', stations: [hot(1, 580, 33.4), hot(2, 330, 35.1)] })).toEqual([
      '500-1000 m: 33,4 °C 1 stazione',
      'Sotto 500 m: 35,1 °C 1 stazione',
    ]);
  });

  it('is there for the rain too', () => {
    expect(
      rows({
        type: 'prolonged_rain',
        stations: [eventStation(1, { rain_total: 60 }, { elevation_m: 1500 })],
      }),
    ).toEqual(['1500-2000 m: 60 mm 1 stazione']);
  });

  it('has nothing for a station whose elevation is not known', () => {
    expect(rows({ stations: [snow(1, null, 20)] })).toEqual([]);
  });
});
