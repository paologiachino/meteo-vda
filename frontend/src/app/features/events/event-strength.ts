import {
  EventAmount,
  EventStation,
  EventType,
  NaturalEvent,
  Parameter,
} from '../../core/meteo-api.types';
import { formatNumber, formatValue } from '../../shared/format';

/** Between a number and its unit: they stay on the same line. */
const NBSP = '\u00a0';

/** What tells how strong an event was at a station, and how it is shown on the map. */
interface Strength {
  amount: EventAmount['name'];
  /** Two moments of the event at a station add up; if not, the most counts. */
  addsUp: boolean;
  /** A station without it cannot be in the event. */
  measuredBy: Parameter;
  text: (value: number) => string;
  /** On the map, where there is no room for the unit. */
  short: (value: number) => string;
  /** From where the colour is darker. Always the same, so that two events can be compared. */
  steps: readonly [number, number, number];
  /** One hue, from light to dark. */
  colours: readonly [string, string, string, string];
}

const RAIN = {
  measuredBy: 'precipitation',
  // Without a ",0", unlike a measured value: these are added up
  text: (value: number) => `${formatNumber(value, 1).replace(/,0$/, '')}${NBSP}mm`,
  short: (value: number) => formatNumber(value, 0),
  colours: ['#b5e2dc', '#5fbfb3', '#1b7d72', '#0b4640'],
} as const;

export const STRENGTH: Record<EventType, Strength> = {
  snowfall: {
    amount: 'snow_rise',
    addsUp: true,
    measuredBy: 'snow_depth',
    text: (value) => `+${formatNumber(value, 0)}${NBSP}cm`,
    short: (value) => `+${formatNumber(value, 0)}`,
    steps: [20, 30, 40],
    colours: ['#b6d5f8', '#6aabf1', '#2370cd', '#0e3d7e'],
  },
  intense_rain: { ...RAIN, amount: 'rain_3_hours', addsUp: false, steps: [30, 45, 60] },
  prolonged_rain: { ...RAIN, amount: 'rain_total', addsUp: true, steps: [80, 120, 180] },
  // How unusual it was, not how hot: the bottom of the valley would always be the darkest
  heat: {
    amount: 'above_normal',
    addsUp: false,
    measuredBy: 'temperature',
    text: (value) => `+${formatValue('temperature', value)}`,
    short: (value) => `+${formatNumber(value, 0)}°`,
    steps: [6, 8, 10],
    colours: ['#fbd2ab', '#f29c50', '#b8540f', '#6b2d08'],
  },
  foehn: {
    amount: 'temperature_rise',
    addsUp: false,
    measuredBy: 'temperature',
    text: (value) => `+${formatValue('temperature', value)}`,
    short: (value) => `+${formatNumber(value, 0)}°`,
    steps: [5, 8, 12],
    colours: ['#d9cdf5', '#ab93e6', '#7350c4', '#3c2478'],
  },
};

/** How strong it was at each station, by its number. */
export function strengths({ type, stations }: NaturalEvent): Map<number, number> {
  const { amount, addsUp } = STRENGTH[type];
  return byStation(stations, amount, addsUp);
}

/** An amount at each station, by its number: two moments add up, or the most counts. */
export function byStation(
  stations: readonly EventStation[],
  amount: EventAmount['name'],
  addsUp: boolean,
): Map<number, number> {
  const found = new Map<number, number>();
  for (const { id, amounts } of stations) {
    const value = amounts.find(({ name }) => name === amount)?.value;
    if (value !== undefined) {
      const before = found.get(id);
      found.set(
        id,
        before === undefined ? value : addsUp ? before + value : Math.max(before, value),
      );
    }
  }
  return found;
}

/** From 0, the lightest colour, to 3. */
export function stepOf(type: EventType, value: number): number {
  return STRENGTH[type].steps.filter((step) => value >= step).length;
}

/** "meno di 20 cm", "20-30 cm", "30-40 cm", "40 cm e oltre". */
export function stepLabels(type: EventType): string[] {
  const { text, steps } = STRENGTH[type];
  // "20 cm": without the sign, and the ",0" of a temperature
  const [a, b, c] = steps.map((step) => text(step).replace('+', '').replace(',0', ''));
  const number = (label: string) => label.split(NBSP)[0];
  return [`meno di ${a}`, `${number(a)}-${b}`, `${number(b)}-${c}`, `${c} e oltre`];
}
