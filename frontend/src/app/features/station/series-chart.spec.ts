import { CHARTED, Charted, seriesChart } from './series-chart';
import { Points, StationData } from './station-series';

const FROM = Date.parse('2026-12-20T00:00:00Z');
const HOUR = 3_600_000;
const DAY = 24 * HOUR;

interface Option {
  xAxis: { min: number; max: number; axisPointer: { snap: boolean } };
  tooltip: { formatter: (params: { axisValue: number }[]) => string };
  series: { type: string; data: unknown[]; areaStyle?: object; tooltip?: object }[];
}

function data(series: StationData['series'], step: 'hour' | 'day' = 'hour'): StationData {
  return {
    station: 7,
    period: step === 'hour' ? '7d' : '1y',
    step,
    from: new Date(FROM),
    to: new Date(FROM + 7 * DAY),
    series,
  };
}
const hours = (...values: (number | null)[]): Points => ({
  step: 'hour',
  points: values.flatMap((value, i) => (value === null ? [] : [{ x: FROM + i * HOUR, value }])),
});
const draw = (parameter: Charted, answer: StationData) => {
  const chart = seriesChart(parameter, answer);
  const option = chart.option as unknown as Option;
  // The first is the one that the mouse follows
  const [pointer, ...series] = option.series;
  return { ...chart, pointer, option: { ...option, series } };
};
const DAY_BELOW_ZERO = { x: FROM, hours: 24, min: -5, max: 3, mean: -1 };
const tooltip = (option: Option, x: number) =>
  option.tooltip.formatter([{ axisValue: x }]).replaceAll('\u00a0', ' ');

describe('seriesChart', () => {
  it('breaks the line where hours are missing, and says how many', () => {
    const { option, missing } = draw(
      'temperature',
      data({ temperature: hours(1, 0, null, null, -2, -3) }),
    );
    expect(option.series).toHaveLength(1);
    expect(option.series[0].data).toEqual([
      [FROM, 1],
      [FROM + HOUR, 0],
      [FROM + 2 * HOUR, null],
      [FROM + 4 * HOUR, -2],
      [FROM + 5 * HOUR, -3],
    ]);
    expect(missing).toBe('Mancano 2 ore.');
  });

  it('counts the hours before the first measure, not those after the last', () => {
    const missing = (...values: (number | null)[]) =>
      draw('temperature', data({ temperature: hours(...values) })).missing;
    expect(missing(null, 1, 2)).toBe('Manca 1 ora.');
    expect(missing(1, 2)).toBeNull();
  });

  it('shows a measure alone between two gaps', () => {
    const { option } = draw('humidity', data({ humidity: hours(50, 51, null, 60, null, 52, 53) }));
    expect(option.series[0].data).toContainEqual(
      expect.objectContaining({ value: [FROM + 3 * HOUR, 60], symbol: 'circle' }),
    );
  });

  it('draws nothing when nothing was measured', () => {
    expect(seriesChart('snow_depth', data({ snow_depth: hours() })).option).toBeNull();
    expect(seriesChart('snow_depth', data({})).option).toBeNull();
  });

  it('has the same time axis for all', () => {
    const all = data({
      temperature: hours(1),
      snow_depth: hours(0, 0),
      precipitation: hours(null, 1),
      wind_speed: hours(1),
      humidity: hours(1),
    });
    for (const parameter of CHARTED) {
      expect(draw(parameter, all).option.xAxis).toMatchObject({ min: FROM, max: FROM + 7 * DAY });
    }
  });

  it('has bars for the precipitation and a filled line for the snow', () => {
    const answer = data({ precipitation: hours(0, 1.5, 2), snow_depth: hours(0, 0) });
    const rain = draw('precipitation', answer);
    expect(rain.option.series[0].type).toBe('bar');
    expect(rain.summary).toBe('Totale 3,5\u00a0mm');
    const snow = draw('snow_depth', answer);
    expect(snow.option.series[0].areaStyle).toBeDefined();
    expect(snow.summary).toBe('Sempre 0\u00a0cm');
  });

  it('is grey where the precipitation was not measured, which is not dry', () => {
    const { option, missing } = draw(
      'precipitation',
      data({ precipitation: hours(null, null, null, 0, 1, null, 0) }),
    );
    expect(option.series[0]).toMatchObject({
      markArea: {
        data: [
          [{ xAxis: FROM }, { xAxis: FROM + 2.5 * HOUR }],
          [{ xAxis: FROM + 4.5 * HOUR }, { xAxis: FROM + 5.5 * HOUR }],
        ],
      },
    });
    expect(missing).toBe('Mancano 4 ore, in grigio.');
  });

  it('writes the wind in km/h, with where it comes from when it is known', () => {
    const { option, summary } = draw(
      'wind_speed',
      data({ wind_speed: hours(10, 5, 0), wind_direction: hours(90, null, 90) }),
    );
    expect(option.series[0].data[0]).toEqual([FROM, 36]);
    expect(summary).toBe('Massimo 36\u00a0km/h');
    expect(tooltip(option, FROM)).toContain('36 km/h da est');
    expect(tooltip(option, FROM + HOUR)).toContain('<b>18 km/h</b>');
    expect(tooltip(option, FROM + 2 * HOUR)).toContain('<b>0 km/h</b>');
  });

  it('has the line under the mouse, and says where nothing was measured', () => {
    const { option } = draw('temperature', data({ temperature: hours(1, null, null, -2) }));
    // Not at the nearest measure, which can be far
    expect(option.xAxis.axisPointer.snap).toBe(false);
    expect(tooltip(option, FROM)).toContain('<b>1,0 °C</b>');
    expect(tooltip(option, FROM + HOUR)).toMatch(/<br>Nessuna misura$/);

    const days = data({ temperature: { step: 'day', points: [DAY_BELOW_ZERO] } }, 'day');
    expect(tooltip(draw('temperature', days).option, FROM + DAY)).toBe(
      '21 dicembre 2026<br>Nessuna misura',
    );
  });

  it('gives all the charts the same points to follow the mouse, whatever was measured', () => {
    const all = data({ temperature: hours(1, null, 2), precipitation: hours(null, 1) });
    const [one, other] = [draw('temperature', all), draw('precipitation', all)];
    // ECharts tells the other charts the number of the series and of the point, not the hour
    expect(one.pointer).toEqual(other.pointer);
    expect(one.pointer.data).toHaveLength(7 * 24 + 1);
    expect(one.pointer.data.slice(0, 2)).toEqual([
      [FROM, 0],
      [FROM + HOUR, 0],
    ]);
    for (const { tooltip } of [...one.option.series, ...other.option.series]) {
      expect(tooltip).toEqual({ show: false });
    }

    const days = data({ temperature: { step: 'day', points: [DAY_BELOW_ZERO] } }, 'day');
    // The first day of the place begins before the midnight of UTC
    days.from = new Date(FROM - HOUR);
    expect(draw('temperature', days).pointer.data[0]).toEqual([FROM, 0]);
  });

  it('has the lowest and the highest of each day, below zero too', () => {
    const { option, summary, missing } = draw(
      'temperature',
      data(
        {
          temperature: {
            step: 'day',
            points: [
              { x: FROM, hours: 24, min: -5, max: 3, mean: -1 },
              { x: FROM + 2 * DAY, hours: 12, min: 1, max: 2, mean: 1.5 },
            ],
          },
        },
        'day',
      ),
    );
    const [low, height, mean] = option.series;
    expect(low.data).toEqual([
      [FROM, -5],
      [FROM + DAY, null],
      [FROM + 2 * DAY, 1],
    ]);
    expect(low).toMatchObject({ stackStrategy: 'all' });
    expect(height.data[0]).toEqual([FROM, 8]);
    expect(mean.data[0]).toMatchObject({ value: [FROM, -1] });
    expect(summary).toBe('Da -5,0\u00a0°C a 3,0\u00a0°C');
    expect(missing).toBe('Manca 1 giorno.');
    expect(tooltip(option, FROM)).toBe(
      '20 dicembre 2026<br><b>da -5,0 °C a 3,0 °C, media -1,0 °C</b>',
    );
    expect(tooltip(option, FROM + 2 * DAY)).toContain('(12 ore misurate)');
  });
});
