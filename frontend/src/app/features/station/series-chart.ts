import { Parameter } from '../../core/meteo-api.types';
import type { ChartOption } from '../../shared/charts/chart-renderer';
import { compass, formatNumber, formatValue, formatWhen, kmh, placeDay } from '../../shared/format';
import { PARAMETER_NAMES } from '../../shared/parameters';
import { Period } from './period';
import { StationData } from './station-series';

/** The quantities with a chart, in the order of the page: the direction is told with the wind. */
export const CHARTED = [
  'temperature',
  'snow_depth',
  'precipitation',
  'wind_speed',
  'humidity',
] as const satisfies readonly Parameter[];
export type Charted = (typeof CHARTED)[number];

export interface SeriesChart {
  parameter: Charted;
  title: string;
  /** The lowest and the highest, or the total: what to know without reading the chart. */
  summary: string;
  /** "Mancano 3 ore." Null when nothing is missing. */
  missing: string | null;
  /** Null when nothing was measured in the period. */
  option: ChartOption | null;
}

const COLOURS: Record<Charted, string> = {
  temperature: '#ff5a4e',
  snow_depth: '#378add',
  precipitation: '#378add',
  wind_speed: '#151b2c',
  humidity: '#6b6558',
};
const GRID = '#ece7dc';
const MUTED = '#6b6558';
const HOUR = 3_600_000;
const DAY = 24 * HOUR;

/** One measure on the chart: the value drawn, the lowest and highest of a day, and what the tooltip says. */
interface Drawn {
  x: number;
  value: number;
  low: number;
  high: number;
  text: string;
}

/** The chart of one quantity, on the time axis that all of them share. */
export function seriesChart(parameter: Charted, data: StationData): SeriesChart {
  const drawn = measures(parameter, data);
  const title = PARAMETER_NAMES[parameter];
  return drawn.length === 0
    ? { parameter, title, summary: '', missing: null, option: null }
    : {
        parameter,
        title,
        summary: summary(parameter, drawn),
        missing: missing(parameter, drawn, data),
        option: option(parameter, drawn, data),
      };
}

function measures(parameter: Charted, { series }: StationData): Drawn[] {
  const answer = series[parameter];
  if (!answer) {
    return [];
  }
  const shown = (value: number) => (parameter === 'wind_speed' ? kmh(value) : value);
  const write = (value: number) => formatValue(parameter, value);
  if (answer.step === 'hour') {
    const directions = new Map(
      series.wind_direction?.step === 'hour'
        ? series.wind_direction.points.map(({ x, value }) => [x, value])
        : [],
    );
    return answer.points.map(({ x, value }) => {
      const direction = parameter === 'wind_speed' && value > 0 ? directions.get(x) : undefined;
      const from = direction === undefined ? '' : ` da ${compass(direction)}`;
      const y = shown(value);
      return { x, value: y, low: y, high: y, text: write(value) + from };
    });
  }
  return answer.points.map(({ x, hours, min = 0, max = 0, mean = 0, total }) => {
    // A day is whole with 23 hours too, when the clocks change
    const part = hours < 23 ? ` (${hours} ore misurate)` : '';
    return total === undefined
      ? {
          x,
          value: shown(mean),
          low: shown(min),
          high: shown(max),
          text: `da ${write(min)} a ${write(max)}, media ${write(mean)}${part}`,
        }
      : { x, value: total, low: total, high: total, text: write(total) + part };
  });
}

function summary(parameter: Charted, drawn: readonly Drawn[]): string {
  // Already in the unit shown
  const write = (value: number) =>
    parameter === 'wind_speed'
      ? `${formatNumber(value, 0)}\u00a0km/h`
      : formatValue(parameter, value);
  if (parameter === 'precipitation') {
    return `Totale ${write(drawn.reduce((sum, { value }) => sum + value, 0))}`;
  }
  const high = write(Math.max(...drawn.map((d) => d.high)));
  if (parameter === 'wind_speed') {
    return `Massimo ${high}`;
  }
  const low = write(Math.min(...drawn.map((d) => d.low)));
  return low === high ? `Sempre ${low}` : `Da ${low} a ${high}`;
}

/** Until the last measure: what comes after it was not read yet, which is not a gap. */
function missing(
  parameter: Charted,
  drawn: readonly Drawn[],
  { step, from }: StationData,
): string | null {
  const last = drawn[drawn.length - 1].x;
  const [length, one, many] = step === 'hour' ? [HOUR, 'ora', 'ore'] : [DAY, 'giorno', 'giorni'];
  const first = step === 'hour' ? from.getTime() : Date.parse(placeDay(from));
  const count = Math.floor((last - first) / length) + 1 - drawn.length;
  const where = parameter === 'precipitation' ? ', in grigio' : '';
  return count <= 0
    ? null
    : `${count === 1 ? `Manca 1 ${one}` : `Mancano ${count} ${many}`}${where}.`;
}

function option(parameter: Charted, drawn: readonly Drawn[], data: StationData): ChartOption {
  const { from, to, step, period } = data;
  const texts = new Map(drawn.map(({ x, text }) => [x, text]));
  return {
    animation: false,
    // The same margins for all: the hours are one under the other
    grid: { left: 40, right: 12, top: 10, bottom: 24 },
    xAxis: {
      type: 'time',
      // Bars would move the axis by half their width, away from the other charts
      containShape: false,
      min: from.getTime(),
      max: to.getTime(),
      minInterval: { '24h': 3 * HOUR, '7d': DAY, '30d': DAY, '1y': 28 * DAY }[period],
      axisLine: { lineStyle: { color: GRID } },
      // The line is under the mouse: where hours are missing the nearest measure is far
      axisPointer: { snap: false },
      axisTick: { show: false },
      splitLine: { show: false },
      axisLabel: {
        color: MUTED,
        hideOverlap: true,
        formatter: (x: number) => axisLabel(x, period),
      },
    },
    yAxis: [
      {
        type: 'value',
        // From 0 where 0 means "nothing"; a temperature has no such floor
        scale: parameter === 'temperature',
        ...(parameter === 'humidity' ? { min: 0, max: 100, interval: 50 } : {}),
        splitNumber: 3,
        axisLabel: {
          color: MUTED,
          formatter: (value: number) => value.toLocaleString('it-IT'),
        },
        splitLine: { lineStyle: { color: GRID } },
      },
      { type: 'value', show: false, min: 0, max: 1 },
    ],
    tooltip: {
      trigger: 'axis',
      confine: true,
      axisPointer: { type: 'line', lineStyle: { color: MUTED } },
      textStyle: { color: '#151b2c', fontSize: 12 },
      formatter: (params: { axisValue: number }[]) => {
        const x: number | undefined = params[0]?.axisValue;
        if (x === undefined) {
          return '';
        }
        const text = texts.get(x);
        return `${tooltipTime(x, step)}<br>${text === undefined ? 'Nessuna misura' : `<b>${text}</b>`}`;
      },
    },
    series: [
      pointer(data),
      ...(parameter === 'precipitation' ? [bars(drawn, data)] : lines(parameter, drawn, step)).map(
        (series) => ({ ...series, tooltip: { show: false } }),
      ),
    ],
  };
}

/**
 * What the mouse follows, never seen: a point for each hour or day of the period, measured or not. ECharts
 * tells the other charts of the group the number of the series and of the point, so it is the first and
 * the same in all of them.
 */
function pointer({ step, from, to }: StationData) {
  const length = step === 'hour' ? HOUR : DAY;
  const first = Math.ceil(from.getTime() / length);
  const last = Math.floor(to.getTime() / length);
  return {
    type: 'line',
    // Its own, not to change that of the measures
    yAxisIndex: 1,
    symbol: 'none',
    silent: true,
    lineStyle: { opacity: 0 },
    data: Array.from({ length: Math.max(0, last - first + 1) }, (_, i) => [
      (first + i) * length,
      0,
    ]),
  };
}

/** Without a bar an hour looks dry: where nothing was measured the chart is grey. */
function bars(drawn: readonly Drawn[], { step, from }: StationData) {
  const length = step === 'hour' ? HOUR : DAY;
  const starts = [from.getTime() - length / 2, ...drawn.map(({ x }) => x)];
  const gaps = drawn.flatMap(({ x }, i) =>
    x - starts[i] > length * 1.5
      ? [[{ xAxis: starts[i] + length / 2 }, { xAxis: x - length / 2 }]]
      : [],
  );
  return {
    type: 'bar',
    data: drawn.map(({ x, value }) => [x, value]),
    itemStyle: { color: COLOURS.precipitation },
    // A month of hours is thinner than the pixels of a phone
    barMinWidth: 1.5,
    barMaxWidth: 14,
    markArea: { silent: true, itemStyle: { color: '#e9e4d8', opacity: 0.6 }, data: gaps },
  };
}

function lines(parameter: Charted, drawn: readonly Drawn[], step: 'hour' | 'day') {
  const color = COLOURS[parameter];
  const broken = withGaps(drawn, step === 'hour' ? HOUR : DAY);
  const line = {
    type: 'line',
    symbol: 'none',
    lineStyle: { color, width: 1.8 },
    itemStyle: { color },
    connectNulls: false,
    ...(parameter === 'snow_depth' ? { areaStyle: { color, opacity: 0.25 } } : {}),
    // A measure alone between two gaps has no line: a dot, or it would not be seen
    data: broken.map(({ x, measure }, i) =>
      measure && !broken[i - 1]?.measure && !broken[i + 1]?.measure
        ? { value: [x, measure.value], symbol: 'circle', symbolSize: 4 }
        : [x, measure ? measure.value : null],
    ),
  };
  if (step === 'hour') {
    return [line];
  }
  // The band from the lowest to the highest: the second is stacked on the first
  const band = {
    type: 'line',
    stack: 'band',
    // Below zero too: by default only values of the same sign are stacked
    stackStrategy: 'all',
    symbol: 'none',
    silent: true,
    lineStyle: { opacity: 0 },
    connectNulls: false,
  };
  return [
    { ...band, data: broken.map(({ x, measure }) => [x, measure ? measure.low : null]) },
    {
      ...band,
      areaStyle: { color, opacity: 0.2 },
      data: broken.map(({ x, measure }) => [x, measure ? measure.high - measure.low : null]),
    },
    line,
  ];
}

/** An empty point where one or more measures are missing: the line stops there. */
function withGaps(drawn: readonly Drawn[], length: number): { x: number; measure: Drawn | null }[] {
  return drawn.flatMap((measure, i) => {
    const gap = i > 0 && measure.x - drawn[i - 1].x > length * 1.5;
    return [
      ...(gap ? [{ x: drawn[i - 1].x + length, measure: null }] : []),
      { x: measure.x, measure },
    ];
  });
}

const HOUR_LABEL = new Intl.DateTimeFormat('it-IT', {
  timeZone: 'Europe/Rome',
  hour: 'numeric',
  minute: '2-digit',
});
const DAY_LABEL = new Intl.DateTimeFormat('it-IT', {
  timeZone: 'Europe/Rome',
  day: 'numeric',
  month: 'short',
});
const MONTH_LABEL = new Intl.DateTimeFormat('it-IT', { timeZone: 'Europe/Rome', month: 'short' });
const WHOLE_DAY = new Intl.DateTimeFormat('it-IT', {
  timeZone: 'Europe/Rome',
  day: 'numeric',
  month: 'long',
  year: 'numeric',
});

function axisLabel(x: number, period: Period): string {
  return (period === '24h' ? HOUR_LABEL : period === '1y' ? MONTH_LABEL : DAY_LABEL).format(x);
}

function tooltipTime(x: number, step: 'hour' | 'day'): string {
  return step === 'hour' ? formatWhen(new Date(x).toISOString()) : WHOLE_DAY.format(x);
}
