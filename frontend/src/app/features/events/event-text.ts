import { EventAmount, NaturalEvent } from '../../core/meteo-api.types';
import {
  compass,
  formatClock,
  formatDay,
  formatNumber,
  formatValue,
  placeDay,
  since,
} from '../../shared/format';
import { STRENGTH, strengths } from './event-strength';

/** Between a number and its unit: they stay on the same line. */
const NBSP = '\u00a0';

/** "Nevicata", "Foehn possibile". */
export function eventTitle(event: NaturalEvent): string {
  switch (event.type) {
    case 'snowfall':
      return 'Nevicata';
    case 'intense_rain':
      return 'Pioggia intensa';
    case 'prolonged_rain':
      return 'Pioggia prolungata';
    case 'heat':
      return 'Caldo anomalo';
    case 'foehn':
      return event.confirmed ? 'Foehn' : 'Foehn possibile';
  }
}

/** "dal 28 dic 14:00" while it goes on, then "23 dic 22:00 - 24 dic 2:00"; the heat, in whole days. */
export function eventWhen(
  { type, start, end, ongoing }: Pick<NaturalEvent, 'type' | 'start' | 'end' | 'ongoing'>,
  now: Date,
): string {
  const from = new Date(start);
  const firstDay = formatDay(from, now);
  if (type === 'heat') {
    // It ends at a midnight, which is of the day after
    const to = new Date(Date.parse(end) - 1);
    const lastDay = formatDay(to, now);
    return ongoing
      ? since(firstDay)
      : firstDay === lastDay
        ? firstDay
        : placeDay(from).slice(0, 7) === placeDay(to).slice(0, 7)
          ? `${firstDay.split(' ')[0]}-${lastDay}`
          : `${firstDay} - ${lastDay}`;
  }
  const first = `${firstDay} ${formatClock(from)}`;
  if (ongoing) {
    return since(first);
  }
  const to = new Date(end);
  return from.getTime() === to.getTime()
    ? first
    : placeDay(from) === placeDay(to)
      ? `${first}-${formatClock(to)}`
      : `${first} - ${formatDay(to, now)} ${formatClock(to)}`;
}

/** How strong it was and where the most, at how many stations, and what to doubt. */
export function eventSummary(event: NaturalEvent): string {
  const stations = new Set(event.stations.map(({ id }) => id)).size;
  const isRain = event.type === 'intense_rain' || event.type === 'prolonged_rain';
  return [
    strongest(event),
    // It can be the gauge
    stations === 1 ? `una sola stazione${isRain ? ', da verificare' : ''}` : `${stations} stazioni`,
    event.with_foehn && 'con foehn',
    event.stations.some((station) => station.may_be_snow) && 'può essere neve',
  ]
    .filter((part) => part)
    .join(' · ');
}

/** "Umidità minima 40 %". */
export function amountText({ name, value }: EventAmount): string {
  switch (name) {
    case 'snow_rise':
      return `Neve ${centimetres(value)}`;
    case 'snow_depth':
      return `Al suolo ${formatValue('snow_depth', value)}`;
    case 'rain_total':
      return `Totale ${millimetres(value)}`;
    case 'rain_1_hour':
      return `In un'ora ${millimetres(value)}`;
    case 'rain_3_hours':
      return `In 3 ore ${millimetres(value)}`;
    case 'rain_24_hours':
      return `In 24 ore ${millimetres(value)}`;
    case 'rain_72_hours':
      return `In 72 ore ${millimetres(value)}`;
    case 'above_normal':
      return `+${formatValue('temperature', value)} sulla norma`;
    case 'highest_temperature':
      return `Massima ${formatValue('temperature', value)}`;
    case 'temperature_rise':
      return `Aumento +${formatValue('temperature', value)}`;
    case 'lowest_humidity':
      return `Umidità minima ${formatValue('humidity', value)}`;
    case 'strongest_wind':
      return `Vento massimo ${formatValue('wind_speed', value)}`;
    case 'wind_direction':
      return `Vento da ${compass(value)}`;
  }
}

/** The most at a station, with its name. */
function strongest(event: NaturalEvent): string | null {
  const found = [...strengths(event)];
  if (found.length === 0) {
    // Found by the rules before these, which the service is about to replace
    return null;
  }
  const [id, value] = found.reduce((a, b) => (b[1] > a[1] ? b : a), found[0]);
  const text = STRENGTH[event.type].text(value);
  const spells = event.stations.filter((station) => station.id === id);
  const inOneHour = spells.some(({ amounts }) =>
    amounts.some((a) => a.name === 'rain_1_hour' && a.value === value),
  );
  const says = {
    snowfall: `Fino a ${text}`,
    intense_rain: `${text} in ${inOneHour ? "un'ora" : '3 ore'}`,
    prolonged_rain: text,
    heat: `Fino a ${text} sulla norma`,
    foehn: `Fino a ${text}`,
  }[event.type];
  const highest = spells[0].amounts.find(({ name }) => name === 'highest_temperature');
  const where = [spells[0].name, highest && formatValue('temperature', highest.value)];
  return `${says} (${where.filter((part) => part).join(', ')})`;
}

function centimetres(value: number): string {
  return `+${formatNumber(value, 0)}${NBSP}cm`;
}

/** Without a ",0", unlike a measured value: these are added up. */
function millimetres(value: number): string {
  return `${formatNumber(value, 1).replace(/,0$/, '')}${NBSP}mm`;
}
