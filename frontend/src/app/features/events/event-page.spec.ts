import { signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Subject } from 'rxjs';

import { event, eventStation } from '../../core/fake-events';
import { station } from '../../core/fake-stations';
import { MeteoApi } from '../../core/meteo-api';
import { EventsAnswer, NaturalEvent } from '../../core/meteo-api.types';
import { Station, StationsStore } from '../../core/stations.store';
import { EventPage } from './event-page';

const START = '2026-12-28T13:00:00+00:00';
const snowfall = event({
  start: START,
  end: '2026-12-29T06:00:00+00:00',
  stations: [
    eventStation(1, { snow_rise: 28 }, { name: 'Pont', elevation_m: 1951, start: START }),
    eventStation(2, { snow_rise: 12 }, { name: 'Eaux Rousses', elevation_m: 1651, start: START }),
    eventStation(3, { snow_rise: 46 }, { name: 'Villaret', elevation_m: 1488, start: START }),
    eventStation(9, { snow_rise: 11 }, { name: 'Ignota', elevation_m: null, start: START }),
  ],
});
const parameters = [{ name: 'snow_depth' as const, at: '2026-12-30T07:00:00Z' }];
const stations = [
  station(1, { name: 'Pont', municipality: 'Valsavarenche', elevation: 1951, parameters }),
  station(2, { name: 'Eaux Rousses', municipality: 'Valsavarenche', elevation: 1651, parameters }),
  station(3, { name: 'Villaret', municipality: 'La Thuile', elevation: 1488, parameters }),
  station(4, { name: 'Introd', municipality: 'Introd', elevation: 1080, parameters }),
];
const ADDRESS = '/eventi/nevicata/20261228T1300Z/1';

describe('EventPage', () => {
  let harness: RouterTestingHarness;
  let asked: { from: Date; to: Date; answer: Subject<EventsAnswer> }[];
  let now: ReturnType<typeof signal<Date>>;

  beforeEach(() => {
    asked = [];
    now = signal(new Date('2026-12-30T08:00:00Z'));
    TestBed.configureTestingModule({
      providers: [
        provideRouter(
          [{ path: 'eventi/:tipo/:inizio/:stazione', component: EventPage }],
          withComponentInputBinding(),
        ),
        {
          provide: StationsStore,
          useValue: {
            stations: signal<readonly Station[]>(stations),
            now,
            lastReadAt: signal('2026-12-30T07:30:00Z'),
            failed: signal(false),
            load: vi.fn(),
          },
        },
        {
          provide: MeteoApi,
          useValue: {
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

  const answer = async (events: NaturalEvent[]) => {
    asked.at(-1)!.answer.next({ calculated_at: START, measured_since: START, events });
    await harness.fixture.whenStable();
  };
  const open = async (address = ADDRESS, events: NaturalEvent[] = [snowfall]) => {
    harness = await RouterTestingHarness.create(address);
    if (asked.length > 0) {
      await answer(events);
    }
  };
  const page = () => harness.routeNativeElement!;
  const plain = (of: Element | null) => of?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const rows = (table: string) =>
    [...page().querySelectorAll(`table[aria-label="${table}"] tbody tr`)].map((row) =>
      // Each piece on its own, as they are seen
      [...row.querySelectorAll('a, button, span, td:not(:has(*))')].map(plain).join(' | '),
    );
  const press = async (selector: string) => {
    page()
      .querySelector(selector)!
      .dispatchEvent(new MouseEvent('click', { bubbles: true }));
    await harness.fixture.whenStable();
  };

  it('asks the events of the days around, and shows the one of the address', async () => {
    await open(ADDRESS, [event({ start: START, stations: [eventStation(50)] }), snowfall]);

    expect([asked[0].from.toISOString(), asked[0].to.toISOString()]).toEqual([
      '2026-12-27T13:00:00.000Z',
      '2026-12-29T13:00:00.000Z',
    ]);
    expect(plain(page().querySelector('h1'))).toBe('Nevicata');
    expect(plain(page())).toContain('28 dic 14:00 - 29 dic 7:00');
    expect(plain(page())).toContain('Fino a +46 cm (Villaret) · 4 stazioni');
    expect(plain(page())).toContain('1 stazione non è in nessuna zona');
  });

  it('has at first the whole region, the strongest first', async () => {
    await open();

    expect(rows('Per quota')).toEqual([
      '1500-2000 m | +20 cm | da +12 a +28 cm · 2 stazioni',
      '1000-1500 m | +46 cm | 1 stazione',
    ]);
    expect(rows('Stazioni').map((row) => row.split(' | ')[0])).toEqual([
      'Villaret',
      'Pont',
      'Eaux Rousses',
      'Ignota',
    ]);
    expect(page().querySelector('a[href="/stazioni/3"]')).not.toBeNull();
  });

  it('has beside the new snow of a station all that is on the ground', async () => {
    await open(ADDRESS, [
      event({
        start: START,
        stations: [
          eventStation(1, { snow_rise: 28, snow_depth: 112 }, { name: 'Pont', start: START }),
          // Found before the service kept it
          eventStation(2, { snow_rise: 12 }, { name: 'Eaux Rousses', start: START }),
        ],
      }),
    ]);

    // Each line on its own, as they are seen
    const values = [...page().querySelectorAll('table[aria-label="Stazioni"] tbody td')];
    expect(values.map((td) => [...td.querySelectorAll('span')].map(plain))).toEqual([
      ['Neve +28 cm', 'Al suolo 112 cm', '24 dic 2:00'],
      ['Neve +12 cm', '24 dic 2:00'],
    ]);
    // The map and the table by elevation stay with the new snow
    expect(plain(page())).toContain('Fino a +28 cm');
  });

  it('has of a heat how much it was over the normal, and under it the temperature', async () => {
    await open('/eventi/caldo/20261228T1300Z/1', [
      event({
        type: 'heat',
        start: START,
        stations: [
          eventStation(
            1,
            { above_normal: 8.5, highest_temperature: 12.4 },
            { name: 'Pont', elevation_m: 1951, start: START },
          ),
        ],
      }),
    ]);

    const lines = [...page().querySelectorAll('table[aria-label="Stazioni"] tbody td span')];
    expect(lines.map(plain)).toEqual(['+8,5 °C sulla norma', 'Massima 12,4 °C', '24 dic 2:00']);
    expect(plain(page().querySelector('table[aria-label="Per quota"] tbody td')!)).toMatch(
      /\+8,5 °C ?Massima 12,4 °C/,
    );
    expect(plain(page())).toContain('negli altri anni in archivio');
  });

  it('leaves only a zone, with its stations out of the event, and has it in the address', async () => {
    await open();
    await press('[aria-label^="Rhêmes e Valsavarenche"]');

    expect(TestBed.inject(Router).url).toBe(`${ADDRESS}?zona=rhemes-e-valsavarenche`);
    expect(plain(page())).toContain('Fino a +28 cm · 2 stazioni su 3');
    expect(rows('Per quota')).toEqual(['1500-2000 m | +20 cm | da +12 a +28 cm · 2 stazioni']);
    expect(rows('Stazioni')).toEqual([
      expect.stringContaining('Pont | Valsavarenche · 1951 m | 28 dic 14:00'),
      expect.stringContaining('Eaux Rousses'),
      "Introd | Introd · 1080 m | fuori dall'evento",
    ]);

    await press('[data-all]');
    expect(TestBed.inject(Router).url).toBe(ADDRESS);
    expect(rows('Stazioni').length).toBe(4);
    // Asked once: it is all in the same answer
    expect(asked.length).toBe(1);
  });

  it('has a menu of the zones too', async () => {
    await open();
    const menu = page().querySelector('select')!;
    menu.value = 'valdigne';
    menu.dispatchEvent(new Event('change'));
    await harness.fixture.whenStable();

    expect(rows('Stazioni')).toEqual([expect.stringContaining('Villaret')]);
  });

  it('leaves only an elevation, within the zone', async () => {
    await open(`${ADDRESS}?quota=1000`);
    expect(rows('Stazioni')).toEqual([expect.stringContaining('Villaret')]);

    await press('table[aria-label="Per quota"] button[aria-pressed="true"]');
    expect(TestBed.inject(Router).url).toBe(ADDRESS);
    await press('table[aria-label="Per quota"] button');
    expect(TestBed.inject(Router).url).toBe(`${ADDRESS}?quota=1500`);
    expect(rows('Stazioni').length).toBe(2);
  });

  it('has on the map only the zones of the elevation chosen, with its values', async () => {
    const all = TestBed.inject(StationsStore).stations as WritableSignal<readonly Station[]>;
    all.set([
      ...stations,
      station(5, { name: 'Orvieille', municipality: 'Valsavarenche', elevation: 2170, parameters }),
    ]);
    const zone = (name: string) =>
      page().querySelector(`app-event-map polygon[aria-label^="${name}"]`)!;
    // Two elevations in a zone: the value and the colour are not the same
    const both = {
      ...snowfall,
      stations: [
        ...snowfall.stations,
        eventStation(5, { snow_rise: 41 }, { name: 'Orvieille', elevation_m: 2170, start: START }),
      ],
    };
    await open(ADDRESS, [both]);
    expect(zone('Rhêmes').getAttribute('aria-label')).toContain('fino a +41');
    const before = zone('Rhêmes').getAttribute('fill');

    const quota = () => page().querySelector<HTMLSelectElement>('[data-quota]')!;
    const chooseQuota = async (value: string) => {
      quota().value = value;
      quota().dispatchEvent(new Event('change'));
      await harness.fixture.whenStable();
    };
    await chooseQuota('1500');
    expect(plain(quota().selectedOptions[0])).toBe('1500-2000 m');
    expect(zone('Rhêmes').getAttribute('aria-label')).toContain('fino a +28');
    expect(zone('Rhêmes').getAttribute('fill')).not.toBe(before);
    expect([...page().querySelectorAll('app-event-map text')].map(plain)).toEqual(['+28']);
    expect(zone('Valdigne').getAttribute('aria-disabled')).toBe('true');
    expect(page().querySelector<HTMLOptionElement>('option[value="valdigne"]')!.disabled).toBe(
      true,
    );

    // Choosing a zone keeps the elevation, and the elevation can be left above the map
    await press('[aria-label^="Rhêmes"]');
    expect(TestBed.inject(Router).url).toBe(`${ADDRESS}?zona=rhemes-e-valsavarenche&quota=1500`);
    expect(plain(page())).toContain('Fino a +28 cm · 2 stazioni su 2');
    await chooseQuota('');
    expect(TestBed.inject(Router).url).toBe(`${ADDRESS}?zona=rhemes-e-valsavarenche`);
    expect(plain(page())).toContain('Fino a +41 cm · 3 stazioni su 4');
  });

  it('says that a zone has nothing at that elevation, when the address asks for it', async () => {
    await open(`${ADDRESS}?zona=valdigne&quota=1500`);
    expect(rows('Stazioni')).toEqual([]);
    expect(plain(page())).toContain('Qui nessuna stazione a questa quota');
    expect(plain(page().querySelector<HTMLSelectElement>('[data-quota]')!.selectedOptions[0])).toBe(
      '1500-2000 m',
    );
  });

  it('ignores a zone and an elevation that do not exist', async () => {
    await open(`${ADDRESS}?zona=ivrea&quota=70`);
    expect(rows('Stazioni').length).toBe(4);
  });

  it('says when the event is not there any more, or never was', async () => {
    await open(ADDRESS, []);
    expect(plain(page())).toContain("Questo evento non c'è più");
    expect(page().querySelector('a[href="/eventi"]')).not.toBeNull();
  });

  it('asks nothing for an address that is not of an event', async () => {
    await open('/eventi/grandine/ieri/1');
    expect(asked).toEqual([]);
    expect(plain(page())).toContain("Questo evento non c'è più");
  });

  it('says that it did not work, and tries again', async () => {
    harness = await RouterTestingHarness.create(ADDRESS);
    asked[0].answer.error(new Error('502'));
    await harness.fixture.whenStable();
    expect(plain(page().querySelector('[role="alert"]'))).toContain('non risponde');

    await press('[role="alert"] button');
    await answer([snowfall]);
    expect(page().querySelector('[role="alert"]')).toBeNull();
    expect(rows('Stazioni').length).toBe(4);
  });

  it('asks again with the stations, and keeps what was chosen', async () => {
    await open(`${ADDRESS}?zona=valdigne`);
    now.set(new Date('2026-12-30T12:00:00Z'));
    await harness.fixture.whenStable();
    expect(asked.length).toBe(2);
    expect(rows('Stazioni').length).toBe(1);
  });
});
