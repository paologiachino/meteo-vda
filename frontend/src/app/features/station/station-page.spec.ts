import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { provideRouter, Router, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { ChartRenderer } from '../../shared/charts/chart-renderer';
import { FakeChartRenderer } from '../../shared/charts/fake-chart-renderer';
import { StationPage } from './station-page';

const at = '2026-12-25T07:00:00Z';

describe('StationPage', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;
  let charts: FakeChartRenderer;

  beforeEach(() => {
    vi.useFakeTimers({ now: new Date('2026-12-25T08:00:00Z'), toFake: ['Date'] });
    charts = new FakeChartRenderer();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter(
          [{ path: 'stazioni/:id', component: StationPage }],
          withComponentInputBinding(),
        ),
        { provide: ChartRenderer, useValue: charts },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => vi.useRealTimers());

  function answerStations(
    values: object[] = [{ name: 'temperature', unit: '°C', value: -2.8, at }],
    parameters: object[] = [
      { name: 'temperature', last_measured_at: '2026-12-20T07:00:00Z' },
      { name: 'snow_depth', last_measured_at: '2026-12-23T07:00:00Z' },
    ],
  ) {
    http.expectOne('/api/v1/stations').flush({
      stations: [
        {
          id: 7,
          name: 'Cogne - Lillaz',
          municipality: 'Cogne',
          latitude: 45.6,
          longitude: 7.4,
          elevation_m: 1613,
          parameters,
        },
      ],
    });
    http.expectOne('/api/v1/stations/latest').flush({ stations: [{ id: 7, values }] });
    http.expectOne('/api/v1/health').flush({ status: 'ok', last_read_at: at });
  }
  const seriesAsked = () => http.match((r) => r.url === '/api/v1/stations/7/series');
  const answerSeries = (values: object[] = [{ at, value: 1 }]) => {
    const asked = seriesAsked();
    asked.forEach((request) => request.flush({ values }));
    return asked.map((r) => r.request.params.get('parameter'));
  };
  async function open(address: string) {
    harness = await RouterTestingHarness.create(address);
  }
  const stable = () => harness.fixture.whenStable();
  const text = () => harness.routeNativeElement!.textContent!.replace(/\s+/g, ' ');
  const press = async (name: string) => {
    [...harness.routeNativeElement!.querySelectorAll('button')]
      .find((b) => b.textContent?.trim() === name)!
      .click();
    await stable();
  };

  it('shows the station, its last values and a chart of what it measures', async () => {
    await open('/stazioni/7');
    answerStations();
    await stable();
    expect(answerSeries()).toEqual(['temperature', 'snow_depth']);
    await stable();

    expect(text()).toContain('Cogne - Lillaz');
    expect(text()).toContain('Cogne · 1613 m');
    expect(text()).toContain('-2,8 °C');
    expect(
      [...harness.routeNativeElement!.querySelectorAll('h2')].map((h) => h.textContent),
    ).toEqual(['Temperatura', 'Neve al suolo']);
    expect(charts.live).toBe(2);
    expect(TestBed.inject(Title).getTitle()).toBe('Cogne - Lillaz · Meteo VdA');
    http.expectNone('/api/v1/stations/7/read');
  });

  it('says it when nothing was measured, today or in the period', async () => {
    await open('/stazioni/7');
    answerStations([]);
    await stable();
    answerSeries([]);
    await stable();
    expect(text()).toContain("Nessuna misura nelle ultime 24 ore. L'ultima è di 23 dic 8:00.");
    expect(text()).toContain('Nessuna misura in questo periodo.');
    expect(charts.live).toBe(0);
  });

  it('has no charts for a station that never measured anything', async () => {
    await open('/stazioni/7');
    answerStations([], []);
    await stable();
    expect(text()).toContain("non c'è nessuna misura");
    expect(text()).not.toContain('7 giorni');
  });

  it('changes the period in the address, and opens as the address says', async () => {
    await open('/stazioni/7?periodo=1a');
    answerStations();
    await stable();
    expect(seriesAsked().map((r) => r.request.params.get('step'))).toEqual(['day', 'day']);
    await press('24 ore');
    expect(TestBed.inject(Router).url).toBe('/stazioni/7?periodo=24h');
    expect(seriesAsked().map((r) => r.request.params.get('step'))).toEqual(['hour', 'hour']);
    await press('7 giorni');
    expect(TestBed.inject(Router).url).toBe('/stazioni/7');
  });

  it('asks the archive again after "Aggiorna", once', async () => {
    await open('/stazioni/7');
    answerStations();
    await stable();
    answerSeries();
    await press('Aggiorna');
    http.expectOne('/api/v1/stations/7/read').flush({ read: true, read_at: at });
    await stable();
    answerStations();
    await stable();
    expect(seriesAsked()).toHaveLength(2);
  });

  it('tries the series again', async () => {
    await open('/stazioni/7');
    answerStations();
    await stable();
    seriesAsked()[0].flush(null, { status: 500, statusText: 'Error' });
    await stable();
    expect(text()).toContain('Non è stato possibile leggere');
    await press('Riprova');
    expect(seriesAsked()).toHaveLength(2);
  });

  it.each(['8', 'abc', '07'])('does not find the station %s', async (id) => {
    await open(`/stazioni/${id}`);
    answerStations();
    await stable();
    expect(text()).toContain('Stazione non trovata');
    http.expectNone((r) => r.url.endsWith('/series'));
  });

  it('offers to try again when the service does not answer', async () => {
    await open('/stazioni/7');
    http.expectOne('/api/v1/stations').flush(null, { status: 502, statusText: 'Bad Gateway' });
    await stable();
    expect(text()).toContain('Il servizio meteo non risponde.');
    // The other two of the first time
    http.match(() => true);
    await press('Riprova');
    answerStations();
    await stable();
    expect(text()).toContain('Cogne - Lillaz');
  });
});
