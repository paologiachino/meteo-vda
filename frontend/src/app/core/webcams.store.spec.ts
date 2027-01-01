import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { webcam } from './fake-webcams';
import { WebcamsStore } from './webcams.store';

describe('WebcamsStore', () => {
  let store: WebcamsStore;
  let http: HttpTestingController;
  const answer = () => http.expectOne('/api/v1/webcams');

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    store = TestBed.inject(WebcamsStore);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('asks once, whoever asks', () => {
    store.load();
    store.load();
    answer().flush({ webcams: [webcam('a')] });
    expect(store.webcams()).toEqual([webcam('a')]);
    store.load();
  });

  it('asks again after a failure', () => {
    store.load();
    answer().flush(null, { status: 502, statusText: 'Bad Gateway' });
    expect([store.failed(), store.webcams()]).toEqual([true, null]);

    store.load();
    expect(store.failed()).toBe(false);
    answer().flush({ webcams: [] });
    expect(store.webcams()).toEqual([]);
  });
});
