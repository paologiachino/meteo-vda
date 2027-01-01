import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Subject } from 'rxjs';

import { event, eventStation } from '../../core/fake-events';
import { thresholds } from '../../core/fake-thresholds';
import { MeteoApi } from '../../core/meteo-api';
import { EventsAnswer, NaturalEvent, Thresholds } from '../../core/meteo-api.types';
import { StationsStore } from '../../core/stations.store';
import { EventsPage } from './events-page';

const snowfall = event({
  start: '2026-12-28T13:00:00+00:00',
  end: '2026-12-30T06:00:00+00:00',
  ongoing: true,
  stations: [
    eventStation(7, { snow_rise: 34 }, { name: 'Lago Goillet' }),
    eventStation(8, { snow_rise: 12 }),
  ],
});
const foehn = event({
  type: 'foehn',
  confirmed: false,
  stations: [
    eventStation(
      1340,
      { temperature_rise: 6.6, lowest_humidity: 39.7, strongest_wind: 9.5 },
      { name: 'La Grande Tête' },
    ),
  ],
});
const rain = event({
  type: 'intense_rain',
  start: '2026-12-29T13:00:00+00:00',
  end: '2026-12-29T14:00:00+00:00',
  stations: [eventStation(3, { rain_total: 20, rain_1_hour: 20, rain_3_hours: 20 })],
});

describe('EventsPage', () => {
  let harness: RouterTestingHarness;
  let asked: { from: Date; to: Date; answer: Subject<EventsAnswer> }[];
  let rules: Subject<Thresholds>;
  let store: {
    stations: ReturnType<typeof signal<unknown>>;
    now: ReturnType<typeof signal<Date>>;
    lastReadAt: ReturnType<typeof signal<string | null | undefined>>;
    failed: ReturnType<typeof signal<boolean>>;
    load: ReturnType<typeof vi.fn>;
  };

  beforeEach(() => {
    asked = [];
    rules = new Subject();
    store = {
      stations: signal<unknown>([]),
      now: signal(new Date('2026-12-30T08:00:00Z')),
      lastReadAt: signal<string | null | undefined>('2026-12-30T06:30:00Z'),
      failed: signal(false),
      load: vi.fn(),
    };
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'eventi', component: EventsPage }], withComponentInputBinding()),
        { provide: StationsStore, useValue: store },
        {
          provide: MeteoApi,
          useValue: {
            thresholds: () => rules,
            events: (from: Date, to: Date) => {
              const answer = new Subject<EventsAnswer>();
              asked.push({ from, to, answer });
              return answer;
            },
          },
        },
      ],
    });
  });

  const open = async (address = '/eventi') => {
    harness = await RouterTestingHarness.create(address);
  };
  const page = () => harness.routeNativeElement!;
  const text = () => page().textContent!.replace(/\s+/g, ' ');
  const answer = async (
    events: NaturalEvent[],
    given: Partial<EventsAnswer> = {},
    of = asked.length - 1,
  ) => {
    asked[of].answer.next({
      calculated_at: '2026-12-30T06:31:00+00:00',
      measured_since: '2025-12-25T00:00:00+00:00',
      events,
      ...given,
    });
    asked[of].answer.complete();
    await harness.fixture.whenStable();
  };
  /** "Heading: titles", for each group. */
  const groups = () =>
    [...page().querySelectorAll('section')].map(
      (group) =>
        `${group.querySelector('h2')?.textContent}: ${[...group.querySelectorAll('a h3')].map((t) => t.textContent?.trim()).join(', ')}`,
    );
  const press = async (label: string) => {
    [...page().querySelectorAll('button')].find((b) => b.textContent?.trim() === label)!.click();
    await harness.fixture.whenStable();
  };

  it('has those going on first, then the latest', async () => {
    await open();
    await answer([rain, snowfall, foehn]);

    expect(groups()).toEqual(['In corso: Nevicata', 'Passati: Pioggia intensa, Foehn possibile']);
    expect(text()).toContain('dal 28 dic 14:00');
    expect(text()).toContain('Fino a +34 cm (Lago Goillet) · 2 stazioni');
    expect(text()).toContain('non è un avviso ufficiale');
    expect(text()).toContain('Cercati oggi 7:31');
    expect(page().querySelector('a[href="/soglie"]')).toBeNull();
  });

  it('has a link to the page of each event', async () => {
    await open();
    await answer([foehn]);

    expect(page().querySelector('section a')?.getAttribute('href')).toBe(
      '/eventi/foehn/20261223T2100Z/1340',
    );
  });

  it('has the sign of its type at each event, as in the filter', async () => {
    await open();
    await answer([rain, foehn]);
    const drawn = (of: Element) => of.querySelector('path')?.getAttribute('d');
    const button = (label: string) =>
      [...page().querySelectorAll('button')].find((b) => b.textContent?.trim() === label)!;

    const [first, second] = page().querySelectorAll('section a');
    expect(drawn(first)).toBe(drawn(button('Piogge')));
    expect(drawn(second)).toBe(drawn(button('Foehn')));
    expect(drawn(first)).not.toBe(drawn(second));
    expect(drawn(button('Tutti'))).toBeUndefined();
  });

  it('filters by type without asking again, and has it in the address', async () => {
    await open();
    await answer([rain, snowfall, foehn]);
    await press('Piogge');

    expect(TestBed.inject(Router).url).toBe('/eventi?tipo=piogge');
    expect(groups()).toEqual(['Passati: Pioggia intensa']);
    expect(asked.length).toBe(1);
    await press('Tutti');
    expect(TestBed.inject(Router).url).toBe('/eventi');
  });

  it('asks again for another period', async () => {
    await open('/eventi?tipo=foehn');
    expect(asked[0].from.toISOString()).toBe('2026-11-30T08:00:00.000Z');
    await answer([foehn]);
    await press('Un anno');

    expect(TestBed.inject(Router).url).toBe('/eventi?tipo=foehn&periodo=1a');
    expect(asked[1].from.toISOString()).toBe('2025-12-30T08:00:00.000Z');
    expect(page().querySelector('[aria-busy="true"]')).not.toBeNull();
    await answer([]);
    expect(groups()).toEqual([]);
    expect(page().querySelector('[aria-busy="true"]')).toBeNull();
  });

  it('filters by season, for which it asks a year', async () => {
    const august = event({ ...rain, start: '2026-08-02T13:00:00+00:00' });
    await open('/eventi?tipo=piogge');
    await answer([]);
    await press('Estate');

    expect(TestBed.inject(Router).url).toBe('/eventi?tipo=piogge&periodo=1a&stagione=estate');
    expect(asked[1].from.toISOString()).toBe('2025-12-30T08:00:00.000Z');
    // The answer of before has no summer: it is not known yet
    expect(text()).not.toContain('Nessun evento');
    await answer([rain, august, foehn]);
    expect(groups()).toEqual(['Passati: Pioggia intensa']);
    await press('Primavera');
    expect(text()).toContain('Nessun evento in questo periodo');
    expect(asked.length).toBe(2);
    await press('Tutte');
    expect(TestBed.inject(Router).url).toBe('/eventi?tipo=piogge&periodo=1a');
  });

  it('has no season in a shorter period', async () => {
    await open('/eventi?stagione=estate');
    expect(asked[0].from.toISOString()).toBe('2025-12-30T08:00:00.000Z');
    await press('3 mesi');
    expect(TestBed.inject(Router).url).toBe('/eventi?periodo=3m');
  });

  it('ignores the answer to a question that was changed', async () => {
    await open();
    await press('3 mesi');
    await answer([foehn], {}, 1);
    await answer([snowfall], {}, 0);

    expect(groups()).toEqual(['Passati: Foehn possibile']);
  });

  it('ignores what does not exist in the address', async () => {
    await open('/eventi?tipo=grandine&periodo=sempre&stagione=monsoni');
    await answer([foehn]);

    expect(groups()).toEqual(['Passati: Foehn possibile']);
    expect(
      [...page().querySelectorAll('[aria-pressed="true"]')].map((b) => b.textContent?.trim()),
    ).toEqual(['Tutti', '30 giorni', 'Tutte']);
  });

  it.each<[string, Partial<EventsAnswer>]>([
    ['Nessun evento in questo periodo. Le misure partono dal 25 dic 2025.', {}],
    ['Non ci sono ancora misure in archivio.', { measured_since: null }],
    ['Gli eventi non sono ancora stati cercati.', { calculated_at: null, measured_since: null }],
  ])('without events: %s', async (says, given) => {
    await open();
    expect(text()).not.toContain('Nessun evento');
    await answer([], given);

    expect(page().querySelector('[role="status"]')?.textContent?.trim()).toBe(says);
  });

  it('explains the rules with the thresholds in use', async () => {
    await open();
    await answer([foehn]);
    // Without them it says nothing that could be false
    expect(text()).not.toContain('stazioni entro');
    rules.next(thresholds());
    await harness.fixture.whenStable();

    expect(text()).toContain('in almeno 3 stazioni entro 20 km');
    expect(groups()).toEqual(['Passati: Foehn possibile']);
  });

  it('has the events also without the rules', async () => {
    await open();
    rules.error(new Error('502'));
    await answer([foehn]);

    expect(groups()).toEqual(['Passati: Foehn possibile']);
    expect(page().querySelector('[role="alert"]')).toBeNull();
  });

  it('says that it did not work, and tries again', async () => {
    await open();
    asked[0].answer.error(new Error('502'));
    await harness.fixture.whenStable();
    expect(page().querySelector('[role="alert"]')?.textContent).toContain('non risponde');

    await press('Riprova');
    await answer([foehn]);

    expect(page().querySelector('[role="alert"]')).toBeNull();
    expect(groups()).toEqual(['Passati: Foehn possibile']);
  });

  it('says it once when nothing answers', async () => {
    store.failed.set(true);
    await open();
    asked[0].answer.error(new Error('502'));
    await harness.fixture.whenStable();

    expect(page().querySelectorAll('[role="alert"]').length).toBe(1);
  });

  it('says since when nothing is read', async () => {
    store.lastReadAt.set('2026-12-27T06:30:00Z');
    await open();
    await answer([{ ...snowfall, ongoing: false }]);

    expect(text()).toContain(
      'Le stazioni non vengono lette da 27 dic 7:30: gli eventi dopo mancano.',
    );
    expect(groups()).toEqual(['Passati: Nevicata']);
  });

  it('asks again with the stations, when the page was left open', async () => {
    await open();
    await answer([]);
    store.now.set(new Date('2026-12-30T12:00:00Z'));
    await harness.fixture.whenStable();

    expect(asked.length).toBe(2);
    expect(asked[1].to.toISOString()).toBe('2026-12-30T12:00:00.000Z');
  });
});
