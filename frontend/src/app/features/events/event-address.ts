import { EventType, NaturalEvent } from '../../core/meteo-api.types';

const TYPES: Record<EventType, string> = {
  snowfall: 'nevicata',
  intense_rain: 'pioggia-intensa',
  prolonged_rain: 'pioggia-prolungata',
  heat: 'caldo',
  foehn: 'foehn',
};

/** What the address says of an event, which has no number: each calculation replaces them all. */
export interface EventAddress {
  type: EventType;
  start: Date;
  station: number;
}

/** For a link: two events of a type that begin together are of other stations. */
export function eventAddress({ type, start, stations }: NaturalEvent) {
  const written = new Date(start).toISOString().replace(/[-:]/g, '').slice(0, 13);
  return ['/eventi', TYPES[type], `${written}Z`, stations[0].id] as const;
}

/** Null when it is not the address of an event. */
export function readEventAddress(
  type: string,
  start: string,
  station: string,
): EventAddress | null {
  const known = Object.entries(TYPES).find(([, address]) => address === type)?.[0];
  const parts = /^(\d{4})(\d\d)(\d\d)T(\d\d)(\d\d)Z$/.exec(start);
  const at = parts && new Date(`${parts[1]}-${parts[2]}-${parts[3]}T${parts[4]}:${parts[5]}:00Z`);
  return known && at && !Number.isNaN(at.getTime()) && /^\d+$/.test(station)
    ? { type: known as EventType, start: at, station: Number(station) }
    : null;
}

/** The one with that station that begins the nearest: a calculation can move its beginning. */
export function findEvent(
  events: readonly NaturalEvent[],
  { type, start, station }: EventAddress,
): NaturalEvent | null {
  const far = (event: NaturalEvent) => Math.abs(Date.parse(event.start) - start.getTime());
  return (
    events
      .filter((event) => event.type === type && event.stations.some(({ id }) => id === station))
      .sort((a, b) => far(a) - far(b))[0] ?? null
  );
}
