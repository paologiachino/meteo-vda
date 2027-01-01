import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';

import { MeteoApi } from './meteo-api';

describe('MeteoApi', () => {
  let api: MeteoApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(MeteoApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('gives the stations and what they measured last', async () => {
    const stations = firstValueFrom(api.stations());
    const latest = firstValueFrom(api.latest());
    http.expectOne('/api/v1/stations').flush({ source: {}, stations: [{ id: 1 }] });
    http.expectOne('/api/v1/stations/latest').flush({ source: {}, stations: [{ id: 2 }] });

    expect(await stations).toEqual([{ id: 1 }]);
    expect(await latest).toEqual([{ id: 2 }]);
  });

  it('asks for a series by hour or by day, with instants in UTC', () => {
    const from = new Date('2026-12-24T00:00:00+01:00');
    const to = new Date('2026-12-25T00:00:00+01:00');
    api.hours(1600, 'snow_depth', from, to).subscribe();
    api.days(1600, 'temperature', from, to).subscribe();

    const [hours, days] = http.match((r) => r.url === '/api/v1/stations/1600/series');
    expect(hours.request.params.toString()).toBe(
      'parameter=snow_depth&from=2026-12-23T23:00:00.000Z&to=2026-12-24T23:00:00.000Z&step=hour',
    );
    expect(days.request.params.get('step')).toBe('day');
  });

  it('asks for the events of a period', () => {
    api
      .events(new Date('2026-01-01T00:00:00+01:00'), new Date('2026-12-31T00:00:00+01:00'))
      .subscribe();

    const { params } = http.expectOne((r) => r.url === '/api/v1/events').request;
    expect(params.toString()).toBe('from=2025-12-31T23:00:00.000Z&to=2026-12-30T23:00:00.000Z');
  });

  it('saves the thresholds with the version they were changed from', () => {
    api.saveThresholds(7, { snow_24_hours: 12 }).subscribe();

    const { method, body } = http.expectOne('/api/v1/events/thresholds').request;
    expect([method, body]).toEqual(['PUT', { based_on: 7, values: { snow_24_hours: 12 } }]);
  });

  it('has a station read with a POST', () => {
    api.read(1600).subscribe();

    const request = http.expectOne('/api/v1/stations/1600/read').request;
    expect([request.method, request.body]).toEqual(['POST', null]);
  });
});
