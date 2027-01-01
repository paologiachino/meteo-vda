import { Parameter } from '../core/meteo-api.types';

const PLACE = 'Europe/Rome';
/** Between a number and its unit: they stay on the same line. */
const NBSP = '\u00a0';
/** The source is read every 4 hours and its last value can be an hour old then. */
const CURRENT_HOURS = 6;
const HOUR_MS = 3_600_000;

const clock = new Intl.DateTimeFormat('it-IT', {
  timeZone: PLACE,
  hour: 'numeric',
  minute: '2-digit',
});
const dayAndMonth = new Intl.DateTimeFormat('it-IT', {
  timeZone: PLACE,
  day: 'numeric',
  month: 'short',
});
const withYear = new Intl.DateTimeFormat('it-IT', {
  timeZone: PLACE,
  day: 'numeric',
  month: 'short',
  year: 'numeric',
});
/** Year, month and day as numbers, to count days of the place. */
const calendar = new Intl.DateTimeFormat('en-CA', { timeZone: PLACE });

const SHOWN: Record<Parameter, { unit: string; digits: number; of?: (value: number) => number }> = {
  temperature: { unit: '°C', digits: 1 },
  humidity: { unit: '%', digits: 0 },
  snow_depth: { unit: 'cm', digits: 0 },
  wind_speed: { unit: 'km/h', digits: 0, of: kmh },
  wind_direction: { unit: '°', digits: 0 },
  precipitation: { unit: 'mm', digits: 1 },
};

const COMPASS = ['nord', 'nord-est', 'est', 'sud-est', 'sud', 'sud-ovest', 'ovest', 'nord-ovest'];

/** Where the wind comes from, from its degrees: 0 and 360 are north. */
export function compass(degrees: number): string {
  return COMPASS[Math.round(degrees / 45) % COMPASS.length];
}

/** From the metres a second of the source. */
export function kmh(metresPerSecond: number): number {
  return metresPerSecond * 3.6;
}

/** "-2,8", without a "-0". */
export function formatNumber(value: number, digits: number): string {
  // A little below zero rounds to -0, which is falsy too
  return (Number(value.toFixed(digits)) || 0).toLocaleString('it-IT', {
    minimumFractionDigits: digits,
    maximumFractionDigits: digits,
  });
}

/** "2 MB", "1,3 GB": of a thousand, as disks are sold. */
export function formatBytes(bytes: number): string {
  const megabytes = bytes / 1e6;
  return megabytes < 1
    ? `${formatNumber(bytes / 1e3, 0)}${NBSP}kB`
    : megabytes < 999.5
      ? `${formatNumber(megabytes, 0)}${NBSP}MB`
      : `${formatNumber(bytes / 1e9, 1)}${NBSP}GB`;
}

/** A value of the API as the site shows it: "-2,8 °C", "9 km/h". */
export function formatValue(parameter: Parameter, value: number): string {
  const { unit, digits, of } = SHOWN[parameter];
  return `${formatNumber(of ? of(value) : value, digits)}${unit === '°' ? '' : NBSP}${unit}`;
}

/** "oggi 4:00", "ieri 23:00", "domani 0:30", "23 dic 4:00", with the year when it is another. In the time of the place. */
export function formatWhen(iso: string, now = new Date()): string {
  const at = new Date(iso);
  const days = dayNumber(now) - dayNumber(at);
  const day =
    days === 0 ? 'oggi' : days === 1 ? 'ieri' : days === -1 ? 'domani' : formatDay(at, now);
  return `${day} ${formatClock(at)}`;
}

/** "23 dic", with the year when it is another. */
export function formatDay(at: Date, now: Date): string {
  const sameYear = calendar.format(at).slice(0, 4) === calendar.format(now).slice(0, 4);
  return (sameYear ? dayAndMonth : withYear).format(at);
}

/** "4:00". */
export function formatClock(at: Date): string {
  return clock.format(at);
}

/** "dal 23 dic", "dall'8 dic": as the number is read. */
export function since(day: string): string {
  return /^(1|8|11) /.test(day) ? `dall'${day}` : `dal ${day}`;
}

/** Too old to be called current. */
export function isOld(iso: string, now = new Date()): boolean {
  return now.getTime() - new Date(iso).getTime() > CURRENT_HOURS * HOUR_MS;
}

/** The day of the place, "2026-12-25". */
export function placeDay(instant: Date): string {
  return calendar.format(instant);
}

function dayNumber(instant: Date): number {
  return Date.parse(calendar.format(instant)) / (24 * HOUR_MS);
}
