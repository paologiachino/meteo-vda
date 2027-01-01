import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { FRESH_MS, StationsStore } from './stations.store';

const INFO = {
  network: 'CF',
  municipality: 'Aosta',
  latitude: 45.7,
  longitude: 7.3,
  parameters: [],
};

describe('StationsStore', () => {
  let store: StationsStore;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    store = TestBed.inject(StationsStore);
    http = TestBed.inject(HttpTestingController);
  });

  function answer(ids: number[], latest: object[]) {
    http
      .expectOne('/api/v1/stations')
      .flush({ stations: ids.map((id) => ({ ...INFO, id, name: `S${id}`, elevation_m: 580 })) });
    http.expectOne('/api/v1/stations/latest').flush({ stations: latest });
  }

  const health = () => http.expectOne('/api/v1/health');

  it('joins the stations with what they measured', () => {
    store.load();
    expect(store.loading()).toBe(true);
    answer(
      [1, 2],
      [
        {
          id: 1,
          values: [{ name: 'temperature', unit: '°C', value: 0, at: '2026-12-25T03:00:00Z' }],
          precipitation_24_hours: { total: 0, unit: 'mm', hours: 20 },
          snow_change_24_hours: 0,
          snow_change_72_hours: -3,
          snow_largest_step_72_hours: 12,
        },
      ],
    );
    health().flush({ status: 'ok', last_read_at: '2026-12-25T04:16:00Z' });

    const [first, second] = store.stations()!;
    expect(first).toMatchObject({
      name: 'S1',
      elevation: 580,
      last: { temperature: { value: 0, at: '2026-12-25T03:00:00Z' } },
      precipitation: { total: 0, hours: 20 },
      snowChange24: 0,
      snowChange72: -3,
      snowLargestStep: 12,
    });
    // Listed, but without an answer: nothing is known, which is not 0
    expect(second).toMatchObject({ last: {}, precipitation: null, snowChange24: null });
    expect(store.lastReadAt()).toBe('2026-12-25T04:16:00Z');
    expect(store.loading()).toBe(false);
  });

  it('shows the stations also when it does not know the last reading', () => {
    store.load();
    answer([1], []);
    health().flush(null, { status: 503, statusText: 'Unavailable' });

    expect(store.stations()).toHaveLength(1);
    expect(store.lastReadAt()).toBeUndefined();
  });

  it('asks again when a page left open is seen again, not before', () => {
    vi.useFakeTimers({ now: new Date('2026-12-25T08:00:00Z'), toFake: ['Date'] });
    const seen = () => document.dispatchEvent(new Event('visibilitychange'));
    const asked = () => http.match('/api/v1/stations').length;
    try {
      vi.setSystemTime(Date.now() + FRESH_MS);
      seen();
      // No page has asked yet
      expect(asked()).toBe(0);
      store.load();
      expect(asked()).toBe(1);
      vi.setSystemTime(Date.now() + FRESH_MS - 1);
      seen();
      expect(asked()).toBe(0);
      vi.setSystemTime(Date.now() + 1);
      seen();
      expect(asked()).toBe(1);
      expect(store.now().getTime()).toBe(Date.now());
    } finally {
      vi.useRealTimers();
    }
  });

  it('keeps what it has when a later answer fails, and tries again', () => {
    store.load();
    answer([1], []);
    health().flush({ status: 'ok', last_read_at: null });
    store.load();
    http.expectOne('/api/v1/stations/latest').flush(null, { status: 500, statusText: 'Error' });

    expect(store.failed()).toBe(true);
    expect(store.stations()).toHaveLength(1);

    store.load();
    expect(store.failed()).toBe(false);
  });
});
