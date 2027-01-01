import { NaturalEvent } from '../../core/meteo-api.types';
import { Station } from '../../core/stations.store';
import { STRENGTH, stepOf, strengths } from './event-strength';
import { Zone, zoneOf, ZONES } from '../../shared/zones/zones';

/** A zone in an event. */
export interface EventZone extends Zone {
  /** 'out': measured, but not in the event. 'none': nobody measured there. */
  state: 'event' | 'out' | 'none';
  /** The most of its stations: "+28", null out of the event. */
  short: string | null;
  colour: string | null;
  /** On a dark colour the text is white. */
  dark: boolean;
  /** "Cogne: fino a +28 cm, 2 stazioni su 3". */
  label: string;
  /** "Fino a +28 cm · 2 stazioni su 3". */
  summary: string;
  /** Its stations in the event. */
  ids: ReadonlySet<number>;
  /** Those that are not, but can measure it; silent since before the event, or not. */
  others: readonly { station: Station; silent: boolean }[];
}

/** Each zone in an event, and how many of its stations are in none. */
export function eventZones(
  event: NaturalEvent,
  stations: readonly Station[],
): { zones: EventZone[]; unplaced: number } {
  const { measuredBy, text, short, colours } = STRENGTH[event.type];
  const found = strengths(event);
  const placed = new Map<string, Station[]>();
  for (const station of stations) {
    const zone = zoneOf(station)?.name;
    if (zone) {
      placed.set(zone, [...(placed.get(zone) ?? []), station]);
    }
  }
  const zones = ZONES.map((zone): EventZone => {
    const here = placed.get(zone.name) ?? [];
    const inside = here.filter(({ id }) => found.has(id));
    const others = here.flatMap((station) => {
      const last = station.parameters.find(({ name }) => name === measuredBy);
      return found.has(station.id) || !last
        ? []
        : [{ station, silent: Date.parse(last.at) < Date.parse(event.start) }];
    });
    const all = inside.length + others.filter(({ silent }) => !silent).length;
    const base = { ...zone, others, ids: new Set(inside.map(({ id }) => id)) };
    if (inside.length === 0) {
      const says = all === 0 ? 'nessuna stazione' : `fuori dall'evento, ${counted(all)}`;
      return {
        ...base,
        state: all === 0 ? 'none' : 'out',
        short: null,
        colour: null,
        dark: false,
        label: `${zone.name}: ${says}`,
        summary: capital(says),
      };
    }
    const most = Math.max(...inside.map(({ id }) => found.get(id)!));
    const step = stepOf(event.type, most);
    const [upTo, count] = [`fino a ${text(most)}`, `${counted(inside.length)} su ${all}`];
    return {
      ...base,
      state: 'event',
      short: short(most),
      colour: colours[step],
      dark: step > 1,
      label: `${zone.name}: ${upTo}, ${count}`,
      summary: `${capital(upTo)} · ${count}`,
    };
  });
  const seen = zones.reduce((sum, { ids }) => sum + ids.size, 0);
  return { zones, unplaced: found.size - seen };
}

function counted(stations: number): string {
  return stations === 1 ? '1 stazione' : `${stations} stazioni`;
}

function capital(text: string): string {
  return text[0].toUpperCase() + text.slice(1);
}
