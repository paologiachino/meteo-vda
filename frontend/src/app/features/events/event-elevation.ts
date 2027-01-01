import { NaturalEvent } from '../../core/meteo-api.types';
import { formatValue } from '../../shared/format';
import { ElevationSlice, sliceName, sliceOf } from '../../shared/elevation-slice';
import { byStation, STRENGTH, strengths } from './event-strength';

export interface ElevationRow extends ElevationSlice {
  /** The middle one of the stations: a sensor that jumped does not move it. */
  value: string;
  /** "da +14 a +60 cm", when they differ. */
  range: string | null;
  /** Of heat, the highest temperature. */
  also: string | null;
  stations: string;
}

/** How strong an event was at each elevation, the highest first. */
export function byElevation(event: NaturalEvent): ElevationRow[] {
  const { text } = STRENGTH[event.type];
  const elevations = new Map(event.stations.map(({ id, elevation_m }) => [id, elevation_m]));
  const highest =
    event.type === 'heat' ? byStation(event.stations, 'highest_temperature', false) : null;
  const values = new Map<number, { value: number; highest?: number }[]>();
  for (const [id, value] of strengths(event)) {
    const elevation = elevations.get(id) ?? null;
    if (elevation !== null) {
      const slice = sliceOf(elevation);
      values.set(slice, [...(values.get(slice) ?? []), { value, highest: highest?.get(id) }]);
    }
  }
  return [...values]
    .sort(([a], [b]) => b - a)
    .map(([from, here]) => {
      const ordered = sorted(here.map(({ value }) => value));
      const hottest = sorted(here.flatMap(({ highest }) => highest ?? []));
      const [least, most] = [text(ordered[0]), text(ordered[ordered.length - 1])];
      return {
        from,
        elevation: sliceName(from),
        value: text(middle(ordered)),
        range: least === most ? null : `da ${least.split('\u00a0')[0]} a ${most}`,
        also: hottest.length ? `Massima ${formatValue('temperature', middle(hottest))}` : null,
        stations: ordered.length === 1 ? `1\u00a0stazione` : `${ordered.length}\u00a0stazioni`,
      };
    });
}

function sorted(values: number[]): number[] {
  return values.sort((a, b) => a - b);
}

function middle(ordered: number[]): number {
  const half = Math.floor(ordered.length / 2);
  return ordered.length % 2 ? ordered[half] : (ordered[half - 1] + ordered[half]) / 2;
}
