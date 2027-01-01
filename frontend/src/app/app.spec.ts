import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { provideRouter, Router, TitleStrategy } from '@angular/router';

import { App } from './app';
import { routes } from './app.routes';
import { PageTitle } from './core/page-title';
import { StationMapRenderer } from './features/map/station-map';

describe('App', () => {
  let page: ComponentFixture<App>;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        { provide: TitleStrategy, useClass: PageTitle },
        { provide: StationMapRenderer, useValue: { render: async () => null } },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    page = TestBed.createComponent(App);
    http = TestBed.inject(HttpTestingController);
  });

  async function open(address: string): Promise<HTMLElement> {
    await TestBed.inject(Router).navigateByUrl(address);
    await page.whenStable();
    return page.nativeElement as HTMLElement;
  }

  it.each([
    ['/', 'Mappa', 'Mappa', "Stazioni meteo della Valle d'Aosta"],
    ['/?grandezza=neve', 'Mappa', 'Mappa', "Stazioni meteo della Valle d'Aosta"],
    ['/neve', 'Neve', 'Neve', 'Neve al suolo'],
    ['/webcam', 'Webcam', 'Webcam'],
    ['/eventi?tipo=foehn', 'Eventi', 'Eventi', 'Eventi naturali'],
    ['/dati', 'Dati', 'Dati'],
    ['/soglie', 'Soglie', undefined, 'Soglie degli eventi'],
    ['/stazioni/1600', 'Stazione', undefined],
    ['/niente', 'Pagina non trovata', undefined],
  ])('%s is the page %s', async (address, title, inMenu, heading = title) => {
    const element = await open(address);

    expect(element.querySelector('main h1')?.textContent).toBe(heading);
    expect(TestBed.inject(Title).getTitle()).toBe(`${title} · Meteo VdA`);
    expect(element.querySelector('nav [aria-current="page"]')?.textContent).toBe(inMenu);
  });

  it('names the source and its licence, and leaves the readings to the page of the data', async () => {
    const element = await open('/neve');
    http.expectOne('/api/v1/stations').flush({ stations: [] });
    http.expectOne('/api/v1/stations/latest').flush({ stations: [] });
    http
      .expectOne('/api/v1/health')
      .flush({ status: 'ok', last_read_at: '2025-12-25T04:16:00+00:00' });
    await page.whenStable();

    const footer = element.querySelector('footer')?.textContent;
    expect(footer).toContain("Regione Autonoma Valle d'Aosta, Centro Funzionale");
    expect(footer).toContain('CC BY 4.0');
    expect(footer).toContain('Dati non validati.');
    expect(footer).not.toContain('lettura');
    expect(element.querySelector('footer button')).toBeNull();
    http.expectNone('/api/v1/collection');
  });

  it('names the source also when the service does not answer', async () => {
    const element = await open('/neve');
    http.expectOne('/api/v1/stations').flush(null, { status: 502, statusText: 'Bad Gateway' });
    await page.whenStable();

    expect(element.querySelector('footer')?.textContent).toContain('Dati non validati.');
  });
});
