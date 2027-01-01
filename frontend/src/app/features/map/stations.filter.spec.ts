import { convertToParamMap } from '@angular/router';

import { station } from '../../core/fake-stations';
import { webcam } from '../../core/fake-webcams';
import { filterStations, filterWebcams, readQuery, writeQuery } from './stations.filter';

const PLAIN = {
  quantity: 'temperature',
  slice: null,
  search: '',
  stations: true,
  webcams: true,
  view: 'map',
  zone: null,
  full: true,
} as const;

describe('the query in the address', () => {
  it('comes back as it was written', () => {
    const query = {
      quantity: 'snow',
      slice: 2500,
      search: 'gran san',
      stations: false,
      webcams: false,
      view: 'zones',
      zone: 'cogne',
      full: false,
    } as const;
    const written = writeQuery(query);
    expect(written).toEqual({
      grandezza: 'neve',
      quota: '2500',
      cerca: 'gran san',
      stazioni: 'no',
      webcam: 'no',
      vista: 'zone',
      zona: 'cogne',
      schermo: 'ridotto',
    });
    expect(readQuery(convertToParamMap(written))).toEqual(query);
  });

  it('is empty for the first choices', () => {
    expect(Object.values(writeQuery(PLAIN)).every((value) => value === null)).toBe(true);
    expect(readQuery(convertToParamMap({}))).toEqual(PLAIN);
  });

  it('has a zone only where the zones are shown, and only one that exists', () => {
    const read = (params: Record<string, string>) => readQuery(convertToParamMap(params));
    expect(read({ zona: 'cogne' })).toEqual(PLAIN);
    expect(read({ vista: 'zone', zona: 'atlantide' })).toEqual({ ...PLAIN, view: 'zones' });
    expect(read({ vista: 'zone', zona: 'cogne' }).zone).toBe('cogne');
  });

  it('ignores what does not exist', () => {
    for (const quota of ['alta', '1700', '-500', '1e3', ' ']) {
      expect(
        readQuery(
          convertToParamMap({ grandezza: 'nebbia', quota, webcam: 'forse', schermo: 'mezzo' }),
        ),
      ).toEqual(PLAIN);
    }
  });
});

describe('filterStations', () => {
  const stations = [
    station(1, { name: 'Rhêmes-Notre-Dame - Chanavey', municipality: 'Rhêmes', elevation: 1690 }),
    station(2, { name: 'Lago Goillet', municipality: 'Valtournenche', elevation: 2541 }),
  ];
  const found = (query: object) =>
    filterStations(stations, { ...PLAIN, ...query }).map((s) => s.id);

  it('searches name and municipality, whatever the accents', () => {
    expect(found({ search: 'RHEMES' })).toEqual([1]);
    expect(found({ search: ' valtour goil ' })).toEqual([2]);
    expect(found({ search: 'null' })).toEqual([]);
  });

  it('applies the search and the elevation together', () => {
    expect(found({})).toEqual([1, 2]);
    expect(found({ slice: 2500 })).toEqual([2]);
    expect(found({ slice: 2500, search: 'rhemes' })).toEqual([]);
    expect(found({ stations: false })).toEqual([]);
  });
});

describe('filterWebcams', () => {
  const webcams = [
    webcam('rhemes', { name: 'Rhêmes-Notre-Dame', elevation_m: 1725 }),
    webcam('pila', { name: 'Pila' }),
  ];
  const found = (query: object) =>
    filterWebcams(webcams, { ...PLAIN, ...query }).map(({ id }) => id);

  it('follows the search, the elevation where it is known, and the button', () => {
    expect(found({})).toEqual(['rhemes', 'pila']);
    expect(found({ search: 'RHEMES' })).toEqual(['rhemes']);
    expect(found({ slice: 1500 })).toEqual(['rhemes']);
    expect(found({ slice: 2000 })).toEqual([]);
    expect(found({ webcams: false })).toEqual([]);
  });
});
