import { Station } from '../../core/stations.store';
import { formatNumber, formatValue, isOld, kmh } from '../../shared/format';
import { RAIN_CLOUD, SNOWFLAKE, THERMOMETER, WIND } from '../../shared/signs';

/** What the map shows, one at a time. */
export type Quantity = 'temperature' | 'snow' | 'precipitation' | 'wind';

/** As the page offers them, as a sentence names them, and as the address writes them. */
export const QUANTITIES: readonly {
  value: Quantity;
  label: string;
  heading: string;
  address: string;
  sign: string;
}[] = [
  {
    value: 'temperature',
    label: 'Temperatura',
    heading: 'Temperatura',
    address: '',
    sign: THERMOMETER,
  },
  { value: 'snow', label: 'Neve', heading: 'Neve al suolo', address: 'neve', sign: SNOWFLAKE },
  {
    value: 'precipitation',
    label: 'Pioggia',
    heading: 'Precipitazioni in 24 ore',
    address: 'pioggia',
    sign: RAIN_CLOUD,
  },
  { value: 'wind', label: 'Vento', heading: 'Vento', address: 'vento', sign: WIND },
];

/** One station's value of the quantity. */
export interface QuantityReading {
  station: Station;
  /** In the unit shown. */
  value: number;
  /** For the marker, which has no room for the unit. */
  short: string;
  text: string;
  at: string;
  old: boolean;
  /** The colour under the value: light, so that the text on it is always dark. */
  colour: string;
}

const OLD = '#e9e4d8';
const BLUES = ['#ffffff', '#e6f1fb', '#b5d4f4', '#85b7eb'];

/** Null when the station did not measure it in the last day. */
export function readQuantity(
  station: Station,
  quantity: Quantity,
  now = new Date(),
): QuantityReading | null {
  const { temperature, snow_depth, precipitation, wind_speed } = station.last;
  switch (quantity) {
    case 'temperature':
      return temperature
        ? reading(
            temperature.value,
            1,
            formatValue('temperature', temperature.value),
            temperature.at,
          )
        : null;
    case 'snow':
      return snow_depth
        ? reading(snow_depth.value, 0, formatValue('snow_depth', snow_depth.value), snow_depth.at)
        : null;
    case 'precipitation':
      return station.precipitation && precipitation
        ? reading(
            station.precipitation.total,
            1,
            formatValue('precipitation', station.precipitation.total),
            precipitation.at,
          )
        : null;
    case 'wind':
      return wind_speed
        ? reading(
            kmh(wind_speed.value),
            0,
            formatValue('wind_speed', wind_speed.value),
            wind_speed.at,
          )
        : null;
  }

  function reading(value: number, digits: number, text: string, at: string): QuantityReading {
    const old = isOld(at, now);
    return {
      station,
      value,
      short: formatNumber(value, digits),
      text,
      at,
      old,
      colour: old ? OLD : colourOf(quantity, value),
    };
  }
}

/** The current ones first; then the coldest, or the most; then by name. */
export function compareReadings(
  quantity: Quantity,
): (a: QuantityReading, b: QuantityReading) => number {
  const sign = quantity === 'temperature' ? 1 : -1;
  return (a, b) =>
    Number(a.old) - Number(b.old) ||
    sign * (a.value - b.value) ||
    a.station.name.localeCompare(b.station.name, 'it');
}

function colourOf(quantity: Quantity, value: number): string {
  const step = (limits: number[]) => limits.filter((limit) => value >= limit).length;
  switch (quantity) {
    case 'temperature':
      return ['#85b7eb', '#b5d4f4', '#e6f1fb', '#faeeda', '#fac775', '#f0997b'][
        step([-5, 0, 5, 10, 20])
      ];
    case 'snow':
      return BLUES[step([1, 30, 80])];
    case 'precipitation':
      return BLUES[step([0.2, 5, 20])];
    case 'wind':
      return ['#ffffff', '#fac775', '#f0997b'][step([12, 30])];
  }
}
