import { ThresholdField, Thresholds } from './meteo-api.types';

const field = (
  name: string,
  unit: string,
  value: number,
  min: number,
  max: number,
  whole = false,
): ThresholdField => ({ name, unit, value, initial: value, min, max, whole });

/** For the tests: the thresholds as the service has them at first. */
export function thresholds(given: Partial<Thresholds> = {}): Thresholds {
  return {
    id: null,
    saved_at: null,
    fields: [
      field('heat_percentage', '%', 90, 50, 99, true),
      field('heat_days', '', 3, 2, 10, true),
      field('heat_stations', '', 3, 2, 50, true),
      field('snow_24_hours', 'cm', 10, 3, 100),
      field('snow_stations', '', 3, 2, 10, true),
      field('rain_1_hour', 'mm', 15, 5, 100),
      field('rain_3_hours', 'mm', 30, 10, 200),
      field('rain_24_hours', 'mm', 50, 20, 400),
      field('rain_72_hours', 'mm', 80, 30, 800),
      field('rain_coldest', '°C', 1, -5, 5),
      field('distance_km', 'km', 20, 5, 50),
      field('foehn_humidity_lost', '%', 30, 10, 60),
      field('foehn_humidity_below', '%', 45, 20, 60),
      field('foehn_temperature_rise', '°C', 3, 1, 10),
      field('foehn_wind_speed', 'm/s', 5, 2, 20),
      field('foehn_stations_together', '', 3, 2, 20, true),
      field('foehn_zones_together', '', 2, 1, 10, true),
      field('foehn_first_month', '', 11, 1, 12, true),
      field('foehn_last_month', '', 3, 1, 12, true),
    ],
    changes: [],
    ...given,
  };
}
