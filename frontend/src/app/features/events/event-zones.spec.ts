import { event, eventStation } from '../../core/fake-events';
import { station } from '../../core/fake-stations';
import { eventZones } from './event-zones';

const AT = '2026-12-24T07:00:00Z';
const measures = [{ name: 'snow_depth' as const, at: AT }];
const stations = [
  station(1, { municipality: 'Cogne', elevation: 1600, parameters: measures }),
  station(2, { municipality: 'Cogne', elevation: 2400, parameters: measures }),
  station(3, { municipality: 'Cogne', elevation: 2000, parameters: measures }),
  station(4, { municipality: 'Ayas', elevation: 1700, parameters: measures }),
  // Not of the snow
  station(5, {
    municipality: 'Aosta',
    elevation: 580,
    parameters: [{ name: 'temperature', at: AT }],
  }),
  // Silent since before the event
  station(6, {
    municipality: 'Champorcher',
    elevation: 1400,
    parameters: [{ name: 'snow_depth', at: '2026-12-01T07:00:00Z' }],
  }),
];
const snowfall = event({
  stations: [
    eventStation(2, { snow_rise: 25 }),
    eventStation(1, { snow_rise: 9 }),
    eventStation(1, { snow_rise: 8 }),
    eventStation(99, { snow_rise: 12 }),
  ],
});

describe('eventZones', () => {
  const { zones, unplaced } = eventZones(snowfall, stations);
  const zone = (name: string) => zones.find((z) => z.name === name)!;

  it('has the most of each zone, with its colour', () => {
    expect(zone('Cogne')).toMatchObject({
      state: 'event',
      short: '+25',
      colour: '#6aabf1',
      label: 'Cogne: fino a +25\u00a0cm, 2 stazioni su 3',
    });
    expect(zone('Cogne').ids).toEqual(new Set([1, 2]));
  });

  it('tells who measured and was not in it from where nobody measured', () => {
    expect(zone("Val d'Ayas")).toMatchObject({
      state: 'out',
      label: "Val d'Ayas: fuori dall'evento, 1 stazione",
    });
    expect(zone('Fondovalle Aosta')).toMatchObject({
      state: 'none',
      label: 'Fondovalle Aosta: nessuna stazione',
    });
    expect(zone('Champorcher').state).toBe('none');
  });

  it('has the others of a zone that measured, or did before', () => {
    expect(zone('Cogne').others).toEqual([{ station: stations[2], silent: false }]);
    expect(zone('Champorcher').others).toEqual([{ station: stations[5], silent: true }]);
    expect(zone('Fondovalle Aosta').others).toEqual([]);
  });

  it('counts those that have no zone', () => {
    expect(unplaced).toBe(1);
  });
});
