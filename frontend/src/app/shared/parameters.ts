import { Parameter } from '../core/meteo-api.types';

export const PARAMETER_NAMES: Record<Parameter, string> = {
  temperature: 'Temperatura',
  humidity: 'Umidità',
  snow_depth: 'Neve al suolo',
  wind_speed: 'Vento',
  wind_direction: 'Direzione del vento',
  precipitation: 'Precipitazioni',
};
