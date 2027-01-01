import { EventType, NaturalEvent } from '../../core/meteo-api.types';
import { placeDay } from '../../shared/format';
import { RAIN_CLOUD, SNOWFLAKE, THERMOMETER, WIND } from '../../shared/signs';

export type EventKind = 'all' | 'snow' | 'rain' | 'heat' | 'foehn';
export type EventPeriod = '30d' | '3m' | '1y';
export type EventSeason = 'all' | 'winter' | 'spring' | 'summer' | 'autumn';

/** As the page offers them, and as the address writes them. */
export const EVENT_KINDS: readonly {
  value: EventKind;
  label: string;
  address: string;
  sign?: string;
}[] = [
  { value: 'all', label: 'Tutti', address: '' },
  { value: 'snow', label: 'Nevicate', address: 'nevicate', sign: SNOWFLAKE },
  { value: 'rain', label: 'Piogge', address: 'piogge', sign: RAIN_CLOUD },
  { value: 'heat', label: 'Caldo', address: 'caldo', sign: THERMOMETER },
  { value: 'foehn', label: 'Foehn', address: 'foehn', sign: WIND },
];

export const EVENT_PERIODS: readonly {
  value: EventPeriod;
  label: string;
  address: string;
  days: number;
}[] = [
  { value: '30d', label: '30 giorni', address: '', days: 30 },
  { value: '3m', label: '3 mesi', address: '3m', days: 92 },
  { value: '1y', label: 'Un anno', address: '1a', days: 365 },
];

/** Those of the weather, of whole months: winter is December, January and February. */
export const EVENT_SEASONS: readonly {
  value: EventSeason;
  label: string;
  address: string;
  months: readonly number[];
}[] = [
  { value: 'all', label: 'Tutte', address: '', months: [] },
  { value: 'winter', label: 'Inverno', address: 'inverno', months: [12, 1, 2] },
  { value: 'spring', label: 'Primavera', address: 'primavera', months: [3, 4, 5] },
  { value: 'summer', label: 'Estate', address: 'estate', months: [6, 7, 8] },
  { value: 'autumn', label: 'Autunno', address: 'autunno', months: [9, 10, 11] },
];

const KIND: Record<EventType, EventKind> = {
  snowfall: 'snow',
  intense_rain: 'rain',
  prolonged_rain: 'rain',
  heat: 'heat',
  foehn: 'foehn',
};

const DAY = 24 * 3_600_000;

/** What the address asks for; what does not exist is all of them. */
export function readKind(address: string | undefined): EventKind {
  return EVENT_KINDS.find((kind) => kind.address === address)?.value ?? 'all';
}

/** What does not exist is 30 days. */
export function readEventPeriod(address: string | undefined): EventPeriod {
  return EVENT_PERIODS.find((period) => period.address === address)?.value ?? '30d';
}

/** What does not exist is all of them. */
export function readSeason(address: string | undefined): EventSeason {
  return EVENT_SEASONS.find((season) => season.address === address)?.value ?? 'all';
}

/** The drawing of a type, the same for the two rains. */
export function eventSign(type: EventType): string {
  return EVENT_KINDS.find((kind) => kind.value === KIND[type])!.sign!;
}

export function isOfKind(event: NaturalEvent, kind: EventKind): boolean {
  return kind === 'all' || KIND[event.type] === kind;
}

/** An event is of the season it begins in. */
export function isOfSeason(event: NaturalEvent, season: EventSeason): boolean {
  const month = Number(placeDay(new Date(event.start)).slice(5, 7));
  return (
    season === 'all' || EVENT_SEASONS.find(({ value }) => value === season)!.months.includes(month)
  );
}

/** Until now. */
export function eventRange(period: EventPeriod, now: Date): { from: Date; to: Date } {
  const { days } = EVENT_PERIODS.find(({ value }) => value === period)!;
  return { from: new Date(now.getTime() - days * DAY), to: now };
}
