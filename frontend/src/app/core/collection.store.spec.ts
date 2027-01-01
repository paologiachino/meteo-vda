import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { CollectionStore, WATCH_MS } from './collection.store';
import { CollectionState } from './meteo-api.types';
import { FRESH_MS, StationsStore } from './stations.store';

const STATE: CollectionState = {
  enabled: true,
  running: false,
  next_at: '2026-12-31T15:15:00Z',
  can_start_at: '2026-12-31T12:15:00Z',
  last_read_at: '2026-12-31T11:23:00Z',
  last_outcome: 'done',
};
const RUNNING = { ...STATE, running: true, next_at: null, last_outcome: null };

describe('CollectionStore', () => {
  let store: CollectionStore;
  let http: HttpTestingController;
  const stations = { load: vi.fn() };

  beforeEach(() => {
    vi.useFakeTimers({ now: new Date('2026-12-31T13:00:00Z') });
    stations.load.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: StationsStore, useValue: stations },
      ],
    });
    store = TestBed.inject(CollectionStore);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => vi.useRealTimers());

  const asked = () => http.match({ method: 'GET', url: '/api/v1/collection' });
  const answer = (state: CollectionState) => {
    const [request, ...others] = asked();
    expect(others).toEqual([]);
    request.flush(state);
  };

  it('asks once, then now and then', () => {
    answer(STATE);
    expect(store.state()).toEqual(STATE);
    vi.advanceTimersByTime(FRESH_MS - WATCH_MS);
    expect(asked()).toHaveLength(0);
    vi.advanceTimersByTime(WATCH_MS);
    expect(asked()).toHaveLength(1);
  });

  it('follows a reading, and has the new values shown at its end', () => {
    answer({ ...STATE, next_at: '2026-12-31T13:00:10Z' });
    // Its time has come
    vi.advanceTimersByTime(WATCH_MS);
    answer(RUNNING);
    vi.advanceTimersByTime(WATCH_MS);
    answer(RUNNING);
    expect(stations.load).not.toHaveBeenCalled();
    vi.advanceTimersByTime(WATCH_MS);
    answer(STATE);
    expect(stations.load).toHaveBeenCalledOnce();
    vi.advanceTimersByTime(WATCH_MS);
    expect(asked()).toHaveLength(0);
  });

  it('does not ask while the page is not seen', () => {
    answer(RUNNING);
    const hidden = vi.spyOn(document, 'hidden', 'get').mockReturnValue(true);
    vi.advanceTimersByTime(3 * WATCH_MS);
    expect(asked()).toHaveLength(0);
    hidden.mockRestore();
    document.dispatchEvent(new Event('visibilitychange'));
    expect(asked()).toHaveLength(1);
  });

  it('keeps what it knew when an answer does not come', () => {
    answer(RUNNING);
    vi.advanceTimersByTime(WATCH_MS);
    asked()[0].flush(null, { status: 502, statusText: 'Bad Gateway' });
    expect(store.state()).toEqual(RUNNING);
    vi.advanceTimersByTime(WATCH_MS);
    expect(asked()).toHaveLength(1);
  });

  it('starts a reading only when asked, once', () => {
    answer(STATE);
    http.expectNone({ method: 'POST' });
    store.start();
    store.start();
    const start = http.expectOne({ method: 'POST', url: '/api/v1/collection' });
    // Another website cannot send JSON
    expect(start.request.body).toEqual({});
    start.flush(RUNNING, { status: 202, statusText: 'Accepted' });
    expect(store.state()).toEqual(RUNNING);
    expect(store.starting()).toBe(false);
  });

  it.each([
    [429, false],
    [503, true],
    [0, true],
  ])('says that it did not start (%d)', (status, problem) => {
    answer(STATE);
    store.start();
    const start = http.expectOne({ method: 'POST', url: '/api/v1/collection' });
    if (status) {
      start.flush(null, { status, statusText: 'No' });
    } else {
      start.error(new ProgressEvent('error'));
    }
    expect(store.starting()).toBe(false);
    // Too soon: the answer to the new question says from when
    expect(store.notStarted()).toBe(problem);
    expect(asked()).toHaveLength(1);
  });
});
