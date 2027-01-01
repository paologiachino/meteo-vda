import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { StationSeries } from './station-series';

describe('StationSeries', () => {
  let series: StationSeries;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), StationSeries],
    });
    series = TestBed.inject(StationSeries);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  const requests = () => http.match((r) => r.url === '/api/v1/stations/7/series');

  it('asks only what the station measures, by hour', () => {
    series.load(7, ['temperature', 'wind_direction'], '24h');
    const asked = requests();
    expect(
      asked.map((r) => [r.request.params.get('parameter'), r.request.params.get('step')]),
    ).toEqual([
      ['temperature', 'hour'],
      ['wind_direction', 'hour'],
    ]);
    asked[0].flush({ values: [{ at: '2026-12-25T03:00:00+00:00', value: 0 }] });
    expect(series.data()).toBeNull();
    asked[1].flush({ values: [] });
    expect(series.data()).toMatchObject({
      period: '24h',
      series: {
        temperature: {
          step: 'hour',
          points: [{ x: Date.parse('2026-12-25T03:00:00Z'), value: 0 }],
        },
        wind_direction: { points: [] },
      },
    });
    expect(series.loading()).toBe(false);
  });

  it('asks by day for the year, without the direction of the wind', () => {
    series.load(7, ['precipitation', 'wind_direction'], '1y');
    const [asked, ...others] = requests();
    expect(others).toEqual([]);
    expect(asked.request.params.get('step')).toBe('day');
    asked.flush({ values: [{ date: '2026-12-25', hours: 20, total: 3 }] });
    expect(series.data()?.series.precipitation?.points).toEqual([
      { x: Date.parse('2026-12-25'), hours: 20, total: 3 },
    ]);
  });

  it('shows only the last answer when the period changes meanwhile', () => {
    series.load(7, ['temperature'], '1y');
    series.load(7, ['temperature'], '24h');
    const [first, second] = requests();
    expect(first.cancelled).toBe(true);
    second.flush({ values: [] });
    expect(series.data()?.period).toBe('24h');
  });

  it('keeps the charts when a later question fails, not those of another station', () => {
    series.load(7, ['temperature'], '7d');
    requests()[0].flush({ values: [] });
    series.load(7, ['temperature'], '1y');
    requests()[0].flush(null, { status: 500, statusText: 'Error' });
    expect(series.failed()).toBe(true);
    expect(series.loading()).toBe(false);
    expect(series.data()?.period).toBe('7d');

    series.load(8, [], '7d');
    expect(series.data()).toBeNull();
    expect(series.loading()).toBe(false);
  });
});
