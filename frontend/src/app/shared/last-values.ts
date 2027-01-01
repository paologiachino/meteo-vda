import { Station } from '../core/stations.store';
import { compass, formatNumber, formatValue, formatWhen, isOld } from './format';

/** What a station measured last of one quantity, as the pages write it. */
export interface LastValue {
  label: string;
  value: string;
  when: string;
  old: boolean;
}

/** In the last 24 hours: what was not measured is absent. */
export function lastValues(station: Station, now: Date): LastValue[] {
  const { last, precipitation } = station;
  const rows: LastValue[] = [];
  const add = (label: string, value: string, at: string) =>
    rows.push({ label, value, when: formatWhen(at, now), old: isOld(at, now) });
  if (last.temperature) {
    add('Temperatura', formatValue('temperature', last.temperature.value), last.temperature.at);
  }
  if (last.snow_depth) {
    add('Neve al suolo', formatValue('snow_depth', last.snow_depth.value), last.snow_depth.at);
  }
  if (last.precipitation) {
    add(
      !precipitation
        ? 'Precipitazioni, ultima ora'
        : precipitation.hours < 24
          ? `Precipitazioni, ${precipitation.hours} ore su 24`
          : 'Precipitazioni, 24 ore',
      formatValue('precipitation', precipitation?.total ?? last.precipitation.value),
      last.precipitation.at,
    );
  }
  if (last.wind_speed) {
    const { value, at } = last.wind_speed;
    // Still air comes from nowhere
    const from =
      last.wind_direction && value > 0 ? ` da ${compass(last.wind_direction.value)}` : '';
    add('Vento', formatValue('wind_speed', value) + from, at);
  }
  if (last.humidity) {
    add('Umidità', formatValue('humidity', last.humidity.value), last.humidity.at);
  }
  return rows;
}

/** "Cogne · 1785 m". */
export function stationPlace({ municipality, elevation }: Station): string {
  return [municipality, elevation === null ? null : `${formatNumber(elevation, 0)} m`]
    .filter((part) => part)
    .join(' · ');
}
