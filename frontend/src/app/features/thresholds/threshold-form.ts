import { ThresholdChange, ThresholdField } from '../../core/meteo-api.types';
import { kmh } from '../../shared/format';

/** What is written in a field: a value for the API, or what is wrong with it. */
export type Entry = { value: number } | { problem: string };

const NBSP = '\u00a0';

export const MONTHS: readonly { value: number; label: string }[] = [
  'Gennaio',
  'Febbraio',
  'Marzo',
  'Aprile',
  'Maggio',
  'Giugno',
  'Luglio',
  'Agosto',
  'Settembre',
  'Ottobre',
  'Novembre',
  'Dicembre',
].map((label, i) => ({ value: i + 1, label }));

/** The label in its group, and the one that can stand alone. */
const LABELS: Record<string, readonly [label: string, alone: string]> = {
  heat_percentage: ['Giorni degli altri anni superati, almeno', 'Caldo, giorni superati'],
  heat_days: ['Giorni di fila, almeno', 'Caldo, giorni di fila'],
  heat_stations: ['Stazioni, almeno', 'Caldo, stazioni'],
  snow_24_hours: ['Neve in 24 ore, almeno', 'Neve in 24 ore'],
  snow_stations: ['Stazioni, almeno', 'Neve, stazioni'],
  rain_1_hour: ["Intensa: in un'ora, almeno", "Pioggia in un'ora"],
  rain_3_hours: ['Intensa: in 3 ore, almeno', 'Pioggia in 3 ore'],
  rain_24_hours: ['Prolungata: in 24 ore, almeno', 'Pioggia in 24 ore'],
  rain_72_hours: ['Prolungata: in 72 ore, almeno', 'Pioggia in 72 ore'],
  rain_coldest: ['Sotto questa temperatura non è pioggia', 'Pioggia, temperatura minima'],
  foehn_humidity_lost: ["Calo dell'umidità, almeno", "Foehn, calo dell'umidità"],
  foehn_humidity_below: ['Umidità, sotto', 'Foehn, umidità'],
  foehn_temperature_rise: ['Aumento della temperatura, almeno', 'Foehn, aumento della temperatura'],
  foehn_wind_speed: ['Vento, almeno', 'Foehn, vento'],
  foehn_stations_together: ['Stazioni insieme, almeno', 'Foehn, stazioni insieme'],
  foehn_zones_together: ['In zone diverse, almeno', 'Foehn, zone diverse'],
  foehn_first_month: ['Si cerca da', 'Foehn, primo mese'],
  foehn_last_month: ['Fino a', 'Foehn, ultimo mese'],
  distance_km: ['Tra stazioni dello stesso evento, al massimo', 'Distanza tra le stazioni'],
};

/** The thresholds of the page. */
export const GROUPS: readonly { title: string; names: readonly string[] }[] = [
  { title: 'Caldo', names: ['heat_percentage', 'heat_days', 'heat_stations'] },
  { title: 'Neve', names: ['snow_24_hours', 'snow_stations'] },
  {
    title: 'Pioggia',
    names: ['rain_1_hour', 'rain_3_hours', 'rain_24_hours', 'rain_72_hours', 'rain_coldest'],
  },
  {
    title: 'Foehn',
    names: [
      'foehn_humidity_lost',
      'foehn_humidity_below',
      'foehn_temperature_rise',
      'foehn_wind_speed',
      'foehn_stations_together',
      'foehn_zones_together',
      'foehn_first_month',
      'foehn_last_month',
    ],
  },
  { title: 'Distanza', names: ['distance_km'] },
];

export function isMonth(name: string): boolean {
  return name === 'foehn_first_month' || name === 'foehn_last_month';
}

export function thresholdLabel(name: string): string {
  return LABELS[name]?.[0] ?? aloneLabel(name);
}

/** "Caldo, giorni di fila". */
export function aloneLabel(name: string): string {
  return LABELS[name]?.[1] ?? name;
}

export function shownUnit({ name, unit }: ThresholdField): string {
  return unit === 'm/s' ? 'km/h' : name === 'foehn_humidity_lost' ? 'punti' : unit;
}

/** As it is written in the field: "15,5", the wind in km/h. */
export function shownValue({ unit }: ThresholdField, value: number): string {
  return (unit === 'm/s' ? kmh(value) : value).toLocaleString('it-IT', {
    maximumFractionDigits: 3,
    useGrouping: false,
  });
}

/** With a comma, as in Italy, or a point. */
export function readEntry(field: ThresholdField, text: string): Entry {
  // Not through the km/h, which would move it a little
  if (text === shownValue(field, field.value)) {
    return { value: field.value };
  }
  const written = /^[-+]?\d+([.,]\d+)?$/.test(text.trim())
    ? Number(text.trim().replace(',', '.'))
    : NaN;
  if (field.whole ? !Number.isInteger(written) : Number.isNaN(written)) {
    return { problem: field.whole ? 'Serve un numero intero' : 'Serve un numero' };
  }
  const value = field.unit === 'm/s' ? Math.round((written / 3.6) * 1e6) / 1e6 : written;
  return value < field.min || value > field.max
    ? { problem: `Da ${shownValue(field, field.min)} a ${shownValue(field, field.max)}` }
    : { value };
}

/** "Neve in 24 ore: da 10 a 12 cm". */
export function changeText({ name, from, to }: ThresholdChange, field: ThresholdField): string {
  const text = (value: number) =>
    isMonth(name)
      ? MONTHS.find((month) => month.value === value)!.label.toLowerCase()
      : shownValue(field, value);
  const unit = shownUnit(field);
  return `${aloneLabel(name)}: da ${text(from)} a ${text(to)}${unit && NBSP + unit}`;
}
