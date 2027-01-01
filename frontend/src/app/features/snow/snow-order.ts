import { Station } from '../../core/stations.store';
import { formatNumber, isOld } from '../../shared/format';

export type SnowOrder = 'depth' | '24h' | '72h';

/** As the page offers them, and as the address writes them. */
export const SNOW_ORDERS: readonly { value: SnowOrder; label: string; address: string }[] = [
  { value: 'depth', label: 'Altezza', address: '' },
  { value: '24h', label: 'Variazione 24 ore', address: '24h' },
  { value: '72h', label: 'Variazione 72 ore', address: '72h' },
];

/** From one hour to the next: more than this is more likely the sensor than the snow. */
export const SUSPICIOUS_STEP_CM = 10;

export interface SnowRow {
  station: Station;
  /** In centimetres. */
  depth: number;
  at: string;
  /** Null without enough hours to compare. */
  change24: number | null;
  change72: number | null;
  /** The jump of the sensor, when there was one in the last 72 hours. */
  jump: number | null;
}

/** What the address asks for; what does not exist is the depth. */
export function readOrder(address: string | undefined): SnowOrder {
  return SNOW_ORDERS.find((order) => order.address === address)?.value ?? 'depth';
}

/** If a station measures the snow, also when it has no recent value. */
export function measuresSnow({ parameters }: Station): boolean {
  return parameters.some(({ name }) => name === 'snow_depth');
}

/** The stations with a recent depth, and how many measure the snow but have none. */
export function snowRows(
  stations: readonly Station[],
  order: SnowOrder,
  now: Date,
): { rows: SnowRow[]; without: number } {
  const measuring = stations.filter(measuresSnow);
  const rows = measuring.flatMap((station): SnowRow[] => {
    const last = station.last.snow_depth;
    const step = station.snowLargestStep;
    return !last || isOld(last.at, now)
      ? []
      : [
          {
            station,
            depth: last.value,
            at: last.at,
            change24: station.snowChange24,
            change72: station.snowChange72,
            jump: step !== null && step > SUSPICIOUS_STEP_CM ? step : null,
          },
        ];
  });
  return { rows: rows.sort(compare(order)), without: measuring.length - rows.length };
}

/**
 * The most first, then by name. By change, those with a jump of the sensor come
 * after the others, not on top as if it had snowed; those without a change are last.
 */
function compare(order: SnowOrder): (a: SnowRow, b: SnowRow) => number {
  const byName = (a: SnowRow, b: SnowRow) => a.station.name.localeCompare(b.station.name, 'it');
  if (order === 'depth') {
    return (a, b) => b.depth - a.depth || byName(a, b);
  }
  const change = (row: SnowRow) => (order === '24h' ? row.change24 : row.change72);
  const group = (row: SnowRow) => (change(row) === null ? 2 : row.jump === null ? 0 : 1);
  return (a, b) => group(a) - group(b) || (change(b) ?? 0) - (change(a) ?? 0) || byName(a, b);
}

/** "+7", "-17", "0"; "n.d." when it is not known. */
export function formatChange(change: number | null): string {
  if (change === null) {
    return 'n.d.';
  }
  const text = formatNumber(change, 0);
  return text !== '0' && change > 0 ? `+${text}` : text;
}
