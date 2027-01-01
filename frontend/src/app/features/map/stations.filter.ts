import type { ParamMap } from '@angular/router';

import { Webcam } from '../../core/meteo-api.types';
import { Station } from '../../core/stations.store';
import { isInSlice, SLICE_M } from '../../shared/elevation-slice';
import { matches } from '../../shared/search';
import { ZONES } from '../../shared/zones/zones';
import { QUANTITIES, Quantity } from './quantity';

/** What the page shows, as the address keeps it: a link gives the same view. */
export interface MapQuery {
  quantity: Quantity;
  /** Where the slice of elevation begins; null for all of them. */
  slice: number | null;
  search: string;
  /** If the stations are shown, on the map and in the list. */
  stations: boolean;
  /** If the webcams are. */
  webcams: boolean;
  /** The street map, or the zones of the region. */
  view: 'map' | 'zones';
  /** The address of the zone whose stations and webcams are listed; null for all of them. */
  zone: string | null;
  /** If the map is as large as the window, as it is at first. */
  full: boolean;
}

const HIDDEN = 'no';
const ZONES_VIEW = 'zone';
const SMALL = 'ridotto';

/** What the address asks for; what does not exist is the first choice. */
export function readQuery(params: ParamMap): MapQuery {
  const find = <T>(options: readonly { value: T; address: string }[], name: string) =>
    (options.find((o) => o.address === params.get(name)) ?? options[0]).value;
  const view = params.get('vista') === ZONES_VIEW ? 'zones' : 'map';
  const zone = ZONES.find(({ address }) => address === params.get('zona'));
  return {
    quantity: find(QUANTITIES, 'grandezza'),
    slice: readSlice(params.get('quota')),
    search: params.get('cerca') ?? '',
    stations: params.get('stazioni') !== HIDDEN,
    webcams: params.get('webcam') !== HIDDEN,
    view,
    zone: view === 'zones' && zone ? zone.address : null,
    full: params.get('schermo') !== SMALL,
  };
}

function readSlice(quota: string | null): number | null {
  return quota !== null && /^\d{1,4}$/.test(quota) && Number(quota) % SLICE_M === 0
    ? Number(quota)
    : null;
}

/** The first choices are left out: the plain address is the plain page. */
export function writeQuery({
  quantity,
  slice,
  search,
  stations,
  webcams,
  view,
  zone,
  full,
}: MapQuery): Record<string, string | null> {
  return {
    grandezza: QUANTITIES.find((q) => q.value === quantity)?.address || null,
    quota: slice === null ? null : String(slice),
    cerca: search || null,
    stazioni: stations ? null : HIDDEN,
    webcam: webcams ? null : HIDDEN,
    vista: view === 'zones' ? ZONES_VIEW : null,
    zona: view === 'zones' ? zone : null,
    schermo: full ? null : SMALL,
  };
}

export function filterStations(stations: readonly Station[], query: MapQuery): Station[] {
  return query.stations
    ? stations.filter(
        (s) =>
          isInSlice(s.elevation, query.slice) &&
          matches(`${s.name} ${s.municipality ?? ''}`, query.search.trim()),
      )
    : [];
}

/** By the same choices. A webcam whose elevation is not known is in no slice. */
export function filterWebcams(webcams: readonly Webcam[], query: MapQuery): Webcam[] {
  return query.webcams
    ? webcams.filter(
        (w) => isInSlice(w.elevation_m, query.slice) && matches(w.name, query.search.trim()),
      )
    : [];
}
