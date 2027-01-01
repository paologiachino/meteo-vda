import { ThresholdField } from '../../core/meteo-api.types';
import { MONTHS, shownUnit, shownValue } from '../thresholds/threshold-form';

const NBSP = '\u00a0';

/** The rules in short, with the thresholds in use. */
export function eventRules(fields: readonly ThresholdField[]): string[] {
  const field = (name: string) => fields.find((f) => f.name === name)!;
  const number = (name: string) => shownValue(field(name), field(name).value);
  const amount = (name: string) => `${number(name)}${NBSP}${shownUnit(field(name))}`;
  const month = (name: string) => MONTHS[field(name).value - 1].label.toLowerCase();
  const [first, last] = [month('foehn_first_month'), month('foehn_last_month')];
  const months = first === last ? `a ${first}` : `da ${first} a ${last}`;
  const count = field('foehn_zones_together').value;
  const zones = count > 1 ? ` in almeno ${count} zone` : '';
  return [
    `Nevicata: in 24 ore almeno ${amount('snow_24_hours')} in più, in almeno ${number('snow_stations')} stazioni entro ${amount('distance_km')}. Il salto improvviso di un sensore non conta.`,
    `Pioggia intensa: almeno ${amount('rain_1_hour')} in un'ora o ${amount('rain_3_hours')} in 3 ore. Prolungata: almeno ${amount('rain_24_hours')} in 24 ore o ${amount('rain_72_hours')} in 72. Basta una stazione.`,
    `Caldo anomalo: per almeno ${number('heat_days')} giorni di fila, in almeno ${number('heat_stations')} stazioni, la massima supera quella del ${number('heat_percentage')}% degli stessi giorni, 15 prima e 15 dopo, negli altri anni in archivio.`,
    `Foehn, ${months}: in 3 ore l'umidità cala di almeno ${amount('foehn_humidity_lost')} e scende sotto il ${number('foehn_humidity_below')}%, la temperatura sale di almeno ${amount('foehn_temperature_rise')} e il vento arriva a ${amount('foehn_wind_speed')}. Almeno ${number('foehn_stations_together')} stazioni${zones}, entro 500 m di quota, lo devono vedere nelle stesse ore.`,
  ];
}
