import { HttpErrorResponse } from '@angular/common/http';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Subject } from 'rxjs';

import { routes } from '../../app.routes';
import { thresholds } from '../../core/fake-thresholds';
import { MeteoApi } from '../../core/meteo-api';
import { Thresholds, ThresholdsSaved } from '../../core/meteo-api.types';

@Component({ template: '' })
class Elsewhere {}

const counts = (snowfall: number) => ({
  snowfall,
  intense_rain: 4,
  prolonged_rain: 2,
  heat: 1,
  foehn: 3,
});

describe('ThresholdsPage', () => {
  let harness: RouterTestingHarness;
  let asked: Subject<Thresholds>[];
  let saved: {
    basedOn: number | null;
    values: Record<string, number>;
    answer: Subject<ThresholdsSaved>;
  }[];

  beforeEach(async () => {
    asked = [];
    saved = [];
    TestBed.configureTestingModule({
      providers: [
        // With its route, which asks before leaving
        provideRouter([
          routes.find(({ path }) => path === 'soglie')!,
          { path: 'altrove', component: Elsewhere },
        ]),
        {
          provide: MeteoApi,
          useValue: {
            thresholds: () => {
              asked.push(new Subject());
              return asked.at(-1);
            },
            saveThresholds: (basedOn: number | null, values: Record<string, number>) => {
              saved.push({ basedOn, values, answer: new Subject() });
              return saved.at(-1)!.answer;
            },
          },
        },
      ],
    });
    harness = await RouterTestingHarness.create('/soglie');
  });

  afterEach(() => vi.restoreAllMocks());

  const page = () => harness.routeNativeElement!;
  const text = () => page().textContent!.replace(/[\s\u00a0]+/g, ' ');
  const settle = () => harness.fixture.whenStable();
  const answer = async (given: Partial<Thresholds> = {}) => {
    asked.at(-1)!.next(thresholds(given));
    asked.at(-1)!.complete();
    await settle();
  };
  const field = (name: string) =>
    page().querySelector<HTMLInputElement | HTMLSelectElement>(`#${name}`)!;
  const write = async (name: string, value: string) => {
    field(name).value = value;
    field(name).dispatchEvent(
      new Event(field(name) instanceof HTMLSelectElement ? 'change' : 'input'),
    );
    await settle();
  };
  const button = (label: string) =>
    [...page().querySelectorAll('button')].find((b) => b.textContent?.trim() === label)!;
  const press = async (label: string) => {
    button(label).click();
    await settle();
  };
  const canSave = () => button('Salva').getAttribute('aria-disabled') !== 'true';
  const refuse = async (status: number) => {
    saved.at(-1)!.answer.error(new HttpErrorResponse({ status }));
    await settle();
  };

  it('has the thresholds in groups, with the heat by month and band', async () => {
    await answer();

    expect([...page().querySelectorAll('h2')].map((h) => h.textContent?.trim())).toEqual([
      'Caldo',
      'Neve',
      'Pioggia',
      'Foehn',
      'Distanza',
      'Modifiche',
    ]);
    expect(field('snow_24_hours').value).toBe('10');
    expect(field('foehn_wind_speed').value).toBe('18');
    // The decimal keyboard of the iPhone has no minus
    expect(
      ['snow_24_hours', 'heat_days', 'heat_low_1', 'rain_coldest'].map((name) =>
        field(name).getAttribute('inputmode'),
      ),
    ).toEqual(['decimal', 'numeric', 'text', 'text']);
    expect(field('foehn_first_month')).toBeInstanceOf(HTMLSelectElement);
    expect(page().querySelectorAll('tbody tr').length).toBe(12);
    expect(page().querySelectorAll('tbody input').length).toBe(36);
    expect(text()).toContain('Nessuna modifica: sono in uso i valori iniziali.');
    // Each has a name for who does not see the page
    for (const input of page().querySelectorAll('input, select')) {
      expect(page().querySelector(`label[for="${input.id}"]`)?.textContent?.trim()).toBeTruthy();
    }
  });

  it('saves all of them, and says what became of the events', async () => {
    await answer({ id: 7 });
    expect(canSave()).toBe(false);
    await press('Salva');
    expect(saved).toEqual([]);

    await write('snow_24_hours', '12,5');
    expect(canSave()).toBe(true);
    await press('Salva');
    // What is written meanwhile would be lost
    expect(field('snow_24_hours').matches(':disabled')).toBe(true);
    await press('Salvataggio…');
    expect(saved.length).toBe(1);
    expect(saved[0].basedOn).toBe(7);
    expect(Object.keys(saved[0].values).length).toBe(53);
    expect(saved[0].values['snow_24_hours']).toBe(12.5);
    expect(saved[0].values['foehn_wind_speed']).toBe(5);

    saved[0].answer.next({ id: 8, before: counts(9), after: counts(6) });
    saved[0].answer.complete();
    await answer({
      id: 8,
      fields: thresholds().fields.map((f) =>
        f.name === 'snow_24_hours' ? { ...f, value: 12.5 } : f,
      ),
      changes: [
        { saved_at: '2025-12-30T08:12:00+00:00', name: 'snow_24_hours', from: 10, to: 12.5 },
      ],
    });

    expect(text()).toContain('Nevicate: da 9 a 6');
    expect(text()).toContain('Piogge intense: da 4 a 4');
    expect(text()).toContain('Neve in 24 ore: da 10 a 12,5 cm');
    expect(text()).toContain('30 dic 2025 9:12');
    expect([field('snow_24_hours').value, canSave()]).toEqual(['12,5', false]);
  });

  it('goes on from what was saved also when it cannot be read again', async () => {
    await answer({ id: 7 });
    await write('snow_24_hours', '12');
    await press('Salva');
    saved[0].answer.next({ id: 8, before: counts(9), after: counts(6) });
    asked.at(-1)!.error(new HttpErrorResponse({ status: 502 }));
    await settle();

    expect(text()).toContain('Nevicate: da 9 a 6');
    expect([field('snow_24_hours').value, canSave()]).toEqual(['12', false]);
    await write('snow_24_hours', '13');
    await press('Salva');
    expect(saved[1].basedOn).toBe(8);
  });

  it('explains a wrong number beside it, and does not save', async () => {
    await answer();
    await write('snow_24_hours', '12');
    await write('heat_low_3', '');

    expect(canSave()).toBe(false);
    const wrong = field('heat_low_3');
    expect(wrong.getAttribute('aria-invalid')).toBe('true');
    expect(
      page().querySelector(`#${wrong.getAttribute('aria-describedby')}`)?.textContent,
    ).toContain('Serve un numero');
    // On a phone its month can be out of sight
    expect(text()).toContain('Da correggere: Caldo a marzo, sotto 1000 m.');

    await write('heat_low_3', '15,5');
    expect(wrong.getAttribute('aria-invalid')).toBeNull();
    expect(canSave()).toBe(true);
  });

  it('on a phone shows the month chosen', async () => {
    await answer();
    await write('month', '3');

    const shown = [...page().querySelectorAll('tbody tr')].filter(
      (row) => !row.classList.contains('max-sm:hidden'),
    );
    expect(shown.length).toBe(1);
    expect(shown[0].querySelector('th')?.textContent?.trim()).toBe('Marzo');
  });

  it('fills in the initial values without saving', async () => {
    const { fields } = thresholds();
    await answer({
      id: 3,
      fields: fields.map((f) => (f.name === 'foehn_wind_speed' ? { ...f, value: 6 } : f)),
    });
    expect(canSave()).toBe(false);
    await press('Valori iniziali');

    expect(field('foehn_wind_speed').value).toBe('18');
    expect(canSave()).toBe(true);
    expect(saved).toEqual([]);
  });

  it('neither overwrites what another page saved nor loses what was written', async () => {
    await answer({ id: 7 });
    await write('snow_24_hours', '12');
    // Written and put back: not a change, and must not undo the other page's
    await write('rain_1_hour', '16');
    await write('rain_1_hour', '15');
    await press('Salva');
    await refuse(409);

    expect(text()).toContain("Le soglie sono state cambiate da un'altra pagina.");
    expect(field('snow_24_hours').value).toBe('12');
    await press('Ricarica');
    await answer({
      id: 8,
      fields: thresholds().fields.map((f) =>
        ['rain_1_hour', 'heat_days'].includes(f.name) ? { ...f, value: 9 } : f,
      ),
    });
    expect(text()).not.toContain("un'altra pagina");
    expect(['snow_24_hours', 'rain_1_hour', 'heat_days'].map((name) => field(name).value)).toEqual([
      '12',
      '9',
      '9',
    ]);
    await press('Salva');
    expect(saved[1].basedOn).toBe(8);
    expect(saved[1].values).toMatchObject({ snow_24_hours: 12, rain_1_hour: 9, heat_days: 9 });
  });

  it.each([
    [503, 'Un calcolo è in corso, riprova tra poco.'],
    [500, 'Non è stato salvato nulla'],
    [0, 'Non è arrivata una risposta'],
    [504, 'Non è arrivata una risposta'],
  ])('keeps what was written after a %d', async (status, says) => {
    await answer();
    await write('snow_24_hours', '12');
    await press('Salva');
    await refuse(status);

    expect(page().querySelector('[role="alert"]')?.textContent).toContain(says);
    expect([field('snow_24_hours').value, canSave()]).toEqual(['12', true]);
  });

  it('asks before leaving what was not saved', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    const router = TestBed.inject(Router);
    await answer();
    const closing = () => {
      const closed = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(closed);
      return closed.defaultPrevented;
    };
    expect(closing()).toBe(false);

    await write('snow_24_hours', '12');
    expect(closing()).toBe(true);
    await router.navigateByUrl('/altrove');
    expect(router.url).toBe('/soglie');
    expect(confirm).toHaveBeenCalledTimes(1);

    await write('snow_24_hours', '10');
    await router.navigateByUrl('/altrove');
    expect(router.url).toBe('/altrove');
    expect(confirm).toHaveBeenCalledTimes(1);
  });

  it('says that they did not come, and tries again', async () => {
    asked[0].error(new HttpErrorResponse({ status: 502 }));
    await settle();
    expect(page().querySelector('[role="alert"]')?.textContent).toContain('non risponde');

    await press('Riprova');
    await answer();
    expect(page().querySelector('[role="alert"]')).toBeNull();
    expect(field('snow_24_hours').value).toBe('10');
  });
});
