import { Location } from '@angular/common';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { station } from '../../core/fake-stations';
import { framed, webcam } from '../../core/fake-webcams';
import { Webcam } from '../../core/meteo-api.types';
import { Station, StationsStore } from '../../core/stations.store';
import { WebcamsStore } from '../../core/webcams.store';
import { MapPage, SEARCH_DELAY_MS } from './map-page';
import { MapView, Margins, StationMapRenderer } from './station-map';

@Component({ template: '' })
class Elsewhere {}

const NOW = '2026-12-25T08:00:00Z';
const at = '2026-12-25T07:00:00Z';
const temperature = (value: number, when = at) => ({ temperature: { value, at: when } });

describe('MapPage', () => {
  const store = {
    stations: signal<readonly Station[] | null>(null),
    lastReadAt: signal<string | null | undefined>(undefined),
    loading: signal(false),
    failed: signal(false),
    now: signal(new Date(NOW)),
    load: vi.fn(),
  };
  const webcams = {
    webcams: signal<readonly Webcam[] | null>(null),
    failed: signal(false),
    load: vi.fn(),
  };
  let view: MapView;
  let covered: () => Margins;
  let harness: RouterTestingHarness;

  beforeEach(() => {
    vi.useFakeTimers({ now: new Date(NOW), toFake: ['Date'] });
    store.load.mockClear();
    webcams.webcams.set([]);
    webcams.failed.set(false);
    store.failed.set(false);
    store.lastReadAt.set(at);
    store.stations.set([
      station(1, { name: 'Lago Goillet', elevation: 2541, last: temperature(-5) }),
      station(2, {
        name: 'Cogne',
        municipality: 'Cogne',
        elevation: 1785,
        last: { ...temperature(-9), snow_depth: { value: 30, at } },
      }),
      station(3, {
        name: 'Donnas',
        elevation: 341,
        last: temperature(-20, '2026-12-24T22:00:00Z'),
      }),
      station(4, { name: 'Bard', elevation: null }),
      station(5, { name: 'Senza posto', latitude: null, longitude: null, last: temperature(4) }),
    ]);
    const handle = {
      show: (shown: MapView) => (view = shown),
      setStyle: async () => true,
      remove: () => undefined,
    };
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: '', pathMatch: 'full', component: MapPage },
          { path: 'altrove', component: Elsewhere },
        ]),
        { provide: StationsStore, useValue: store },
        { provide: WebcamsStore, useValue: webcams },
        {
          provide: StationMapRenderer,
          useValue: {
            render: async (_element: unknown, _style: unknown, over: () => Margins) => {
              covered = over;
              return handle;
            },
          },
        },
      ],
    });
  });
  afterEach(() => vi.useRealTimers());

  async function open(address: string) {
    harness = await RouterTestingHarness.create(address);
    await harness.fixture.whenStable();
  }
  const page = () => harness.routeNativeElement!;
  const names = () =>
    [...page().querySelectorAll('li a > span:first-child > span:first-child')].map((e) =>
      e.textContent?.trim(),
    );
  const onMap = () => view.markers.map((marker) => marker.id);
  const press = async (text: string) => {
    [...page().querySelectorAll('button')].find((b) => b.textContent?.trim() === text)!.click();
    await harness.fixture.whenStable();
  };
  const quota = () => page().querySelector<HTMLSelectElement>('[data-quota]')!;
  const chooseQuota = async (value: string) => {
    quota().value = value;
    quota().dispatchEvent(new Event('change'));
    await harness.fixture.whenStable();
  };
  const type = (text: string) => {
    const input = page().querySelector('input')!;
    input.value = text;
    input.dispatchEvent(new Event('input'));
  };
  const address = () => TestBed.inject(Router).url;

  it('lists the coldest first and the old ones last, and maps those with a position', async () => {
    await open('/');
    expect(store.load).toHaveBeenCalledOnce();
    expect(names()).toEqual(['Cogne', 'Lago Goillet', 'Senza posto', 'Donnas']);
    expect(onMap()).toEqual([2, 1, 3]);
    expect(view.markers[2]).toMatchObject({ short: '-20,0', old: true });
    expect(view.markers[2].label).toBe('Donnas: temperatura -20,0\u00a0°C, ieri 23:00');
    expect(page().querySelector('li:last-child')?.textContent).toContain('ieri 23:00');
    expect(page().textContent).toContain('1 stazione non ha questa misura');
  });

  it('changes the quantity, in the address too', async () => {
    await open('/');
    await press('Neve');
    expect(onMap()).toEqual([2]);
    expect(address()).toBe('/?grandezza=neve');
    await press('Temperatura');
    expect(address()).toBe('/');
  });

  it('opens as the address says', async () => {
    await open('/?quota=2500&cerca=lago');
    expect(names()).toEqual(['Lago Goillet']);
    expect(page().querySelector('input')?.value).toBe('lago');
    expect(quota().selectedOptions[0].textContent?.trim()).toBe('2500-3000\u00a0m');
  });

  it('has the elevations of the events, those with a station', async () => {
    await open('/');
    expect([...quota().options].map((option) => option.textContent?.trim())).toEqual([
      'Tutte',
      '2500-3000\u00a0m',
      '1500-2000\u00a0m',
      'Sotto 500\u00a0m',
    ]);
    // The lowest too: its address is a zero
    await chooseQuota('0');
    expect(names()).toEqual(['Donnas']);
    expect(onMap()).toEqual([3]);
    expect(address()).toBe('/?quota=0');
    await chooseQuota('');
    expect(names()).toHaveLength(4);
    expect(address()).toBe('/');
  });

  it('shows all of them when the address asks for an elevation without stations', async () => {
    await open('/?quota=4000');
    expect(names()).toHaveLength(4);
    expect(quota().selectedOptions[0].textContent?.trim()).toBe('Tutte');
  });

  it('searches while typing, and writes the address once', async () => {
    await open('/');
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate');
    type('co');
    type('cogn');
    await harness.fixture.whenStable();
    expect(names()).toEqual(['Cogne']);
    expect(onMap()).toEqual([2]);
    await new Promise((resolve) => setTimeout(resolve, SEARCH_DELAY_MS + 50));
    expect(navigate).toHaveBeenCalledOnce();
    expect(address()).toBe('/?cerca=cogn');
  });

  it('writes nothing after the page was left', async () => {
    await open('/');
    type('cogn');
    await harness.navigateByUrl('/altrove');
    await new Promise((resolve) => setTimeout(resolve, SEARCH_DELAY_MS + 50));
    expect(address()).toBe('/altrove');
  });

  it('goes back to the plain page from the menu', async () => {
    await open('/?grandezza=neve&cerca=cogne');
    await harness.navigateByUrl('/');
    await harness.fixture.whenStable();
    expect(names()).toHaveLength(4);
    expect(page().querySelector('input')?.value).toBe('');
  });

  it('opens the popover of a marker, and closes it when the filters leave it out', async () => {
    await open('/');
    view.pick(2);
    await harness.fixture.whenStable();
    expect(view.open).toBe(2);
    expect(view.content.textContent).toContain('Apri la stazione');
    await chooseQuota('2500');
    expect(view.open).toBeNull();
  });

  describe('with the webcams', () => {
    beforeEach(() =>
      webcams.webcams.set([
        webcam('cogne', { name: 'Cogne', latitude: 45.6, longitude: 7.35, elevation_m: 1544 }),
        framed('rhemes', { name: 'Val di Rhêmes' }),
        webcam('ollomont', { name: 'Ollomont', latitude: null, longitude: null }),
      ]),
    );
    const popover = () => view.content;

    it('has their pins when it opens, after the stations, which have the room first', async () => {
      await open('/');
      expect(webcams.load).toHaveBeenCalled();
      expect(onMap()).toEqual([2, 1, 3, 'cogne', 'rhemes']);
      expect(view.markers[3]).toMatchObject({ at: [7.35, 45.6], label: 'Webcam Cogne, LoveVda' });
      expect(view.markers[3].sign).toBeTruthy();
      expect(view.markers[0].sign).toBeUndefined();
      expect(names()).toHaveLength(4);
    });

    it('hides them with the button, in the address too', async () => {
      await open('/');
      await press('Webcam');
      expect(onMap()).toEqual([2, 1, 3]);
      expect(address()).toBe('/?webcam=no');
      await press('Webcam');
      expect(onMap()).toContain('cogne');
      expect(address()).toBe('/');
    });

    it('filters them as the stations, when their elevation is known', async () => {
      await open('/?cerca=cogne');
      expect(onMap()).toEqual([2, 'cogne']);
      await harness.navigateByUrl('/?quota=1500');
      await harness.fixture.whenStable();
      expect(onMap()).toEqual([2, 'cogne']);
    });

    it('opens the popover with the photo and its source, and goes to that of a station', async () => {
      await open('/');
      view.pick('cogne');
      await harness.fixture.whenStable();
      expect(view.open).toBe('cogne');
      expect(popover().querySelector('img')?.alt).toBe('Webcam Cogne');
      expect(popover().textContent).toContain('LoveVda');
      expect(popover().textContent).not.toContain('Apri la stazione');
      view.pick(2);
      await harness.fixture.whenStable();
      expect(popover().querySelector('img')).toBeNull();
      expect(popover().textContent).toContain('Apri la stazione');
    });

    it('opens the one of a link, and keeps it when another quantity is chosen', async () => {
      await open('/?apri=cogne');
      expect(view.open).toBe('cogne');
      await press('Neve');
      expect(address()).toBe('/?grandezza=neve');
      expect(view.open).toBe('cogne');
      view.pick(null);
      await harness.fixture.whenStable();
      expect(view.open).toBeNull();
    });

    it.each(['niente', 'ollomont'])('opens the map only for a link to %s', async (id) => {
      await open(`/?apri=${id}`);
      expect(view.open).toBeNull();
      expect(onMap()).toHaveLength(5);
    });
  });

  describe('with the zones', () => {
    beforeEach(() => {
      webcams.webcams.set([
        webcam('cogne', { name: 'Cogne centro', latitude: 45.608, longitude: 7.355 }),
        webcam('aosta', { name: 'Aosta', latitude: 45.7378, longitude: 7.3195 }),
      ]);
      Element.prototype.scrollIntoView = vi.fn();
    });
    const pictures = () =>
      [...page().querySelectorAll('app-webcam-list li button > span:first-child')].map((e) =>
        e.firstElementChild?.textContent?.trim(),
      );
    const zona = () => page().querySelector<HTMLSelectElement>('[data-zona]');
    const pressZone = async (zone: string | null) => {
      view.press(zone);
      await harness.fixture.whenStable();
    };

    it('opens on the street map, and goes to the zones and back', async () => {
      await open('/');
      expect(view.zones).toBe(false);
      expect(zona()).toBeNull();
      await press('Zone');
      expect(view.zones).toBe(true);
      expect(zona()?.options).toHaveLength(18);
      expect(address()).toBe('/?vista=zone');
      await pressZone('cogne');
      await press('Cartina');
      expect(view).toMatchObject({ zones: false, zone: null });
      expect(names()).toHaveLength(4);
      expect(address()).toBe('/');
    });

    it('lists the stations and the webcams of the zone pressed, and keeps the other pins', async () => {
      await open('/?vista=zone');
      expect(pictures()).toEqual(['Cogne centro', 'Aosta']);
      await pressZone('cogne');
      expect(view.zone).toBe('cogne');
      expect(names()).toEqual(['Cogne']);
      expect(pictures()).toEqual(['Cogne centro']);
      expect(page().textContent).not.toContain('non ha questa misura');
      expect(onMap()).toEqual([2, 1, 3, 'cogne', 'aosta']);
      expect(address()).toBe('/?vista=zone&zona=cogne');
      await pressZone('cogne');
      expect(names()).toHaveLength(4);
      expect(address()).toBe('/?vista=zone');
    });

    it('opens as the address says, and the menu and its button change the zone', async () => {
      await open('/?vista=zone&zona=cogne');
      expect(zona()?.value).toBe('cogne');
      expect(names()).toEqual(['Cogne']);
      zona()!.value = 'fondovalle-aosta';
      zona()!.dispatchEvent(new Event('change'));
      await harness.fixture.whenStable();
      expect(names()).toEqual([]);
      expect(pictures()).toEqual(['Aosta']);
      await press('Tutta la Valle');
      expect(zona()?.value).toBe('');
      expect(names()).toHaveLength(4);
    });

    it('lists in the zone only what is not hidden', async () => {
      await open('/?vista=zone&zona=cogne');
      await press('Stazioni');
      expect(names()).toEqual([]);
      expect(pictures()).toEqual(['Cogne centro']);
      await press('Webcam');
      expect(pictures()).toEqual([]);
      expect(page().textContent).toContain('Le stazioni e le webcam sono nascoste');
      await press('Stazioni');
      expect(names()).toEqual(['Cogne']);
      expect(pictures()).toEqual([]);
    });

    it('opens the pin of a webcam of the list, and keeps the zone', async () => {
      await open('/?vista=zone&zona=cogne&schermo=ridotto');
      page().querySelector<HTMLButtonElement>('app-webcam-list button')!.click();
      await harness.fixture.whenStable();
      expect(view.open).toBe('cogne');
      expect(view.content.querySelector('img')?.alt).toBe('Webcam Cogne centro');
      expect(Element.prototype.scrollIntoView).toHaveBeenCalled();
      view.pick(1);
      await harness.fixture.whenStable();
      expect(view).toMatchObject({ open: 1, zone: 'cogne' });
    });
  });

  describe('as large as the window', () => {
    const named = (name: string) =>
      page().querySelector<HTMLButtonElement>(`button[aria-label="${name}"]`);
    const settle = async () => {
      // "Back" comes as an event of its own
      await new Promise((resolve) => setTimeout(resolve));
      await harness.fixture.whenStable();
    };
    const written = () => new Promise((resolve) => setTimeout(resolve, SEARCH_DELAY_MS + 50));
    const enlarge = async () => {
      named('Mappa a schermo intero')!.click();
      await settle();
    };
    const reduce = async () => {
      named('Riduci la mappa')!.click();
      await settle();
    };
    const box = (heading: string) =>
      [...page().querySelectorAll('app-map-box')].find((b) =>
        b.querySelector('h1, h2')?.textContent?.includes(heading),
      )!;
    const isOpen = (heading: string) =>
      box(heading).querySelector('button')!.getAttribute('aria-expanded') === 'true';
    const onPage = (wide: boolean) =>
      vi.stubGlobal('matchMedia', () => ({
        matches: wide,
        addEventListener: () => undefined,
        removeEventListener: () => undefined,
      }));
    beforeEach(() => {
      onPage(true);
      // Listens to "back", as in the app
      TestBed.inject(Router).initialNavigation();
    });
    afterEach(() => vi.unstubAllGlobals());

    it('has the filters in a box and the stations with the webcams in the other', async () => {
      webcams.webcams.set([webcam('cogne', { name: 'Cogne', latitude: 45.6, longitude: 7.35 })]);
      await open('/?vista=zone&schermo=ridotto');
      expect(page().querySelector('app-map-box')).toBeNull();
      const map = page().querySelector('app-station-map');
      await enlarge();
      // The same map: where it was and its zoom stay
      expect(page().querySelector('app-station-map')).toBe(map);
      expect([isOpen('Filtri'), isOpen('Stazioni e webcam')]).toEqual([true, true]);
      const filters = box('Filtri');
      expect(filters.textContent).toMatch(/Temperatura.*Neve.*Stazioni.*Webcam.*Cartina.*Zone/s);
      expect(filters.querySelectorAll('[data-zona], [data-quota], input')).toHaveLength(3);
      const list = box('Stazioni e webcam');
      expect(list.querySelectorAll('app-station-list li')).toHaveLength(4);
      expect(list.querySelectorAll('app-webcam-list li')).toHaveLength(1);
      expect(list.textContent).toContain('Centro Funzionale');
      // Each of them once
      expect(page().querySelectorAll('[data-quota]')).toHaveLength(1);
      expect(page().querySelectorAll('h1')).toHaveLength(1);

      await chooseQuota('2500');
      expect(names()).toEqual(['Lago Goillet']);
      await reduce();
      expect(page().querySelector('app-map-box')).toBeNull();
      expect(names()).toEqual(['Lago Goillet']);
    });

    it('leaves free the part of the map at the right of the list and under the filters', async () => {
      await open('/');
      const at = (element: Element, x: number, y: number, width: number, height: number) =>
        vi
          .spyOn(element, 'getBoundingClientRect')
          .mockReturnValue(new DOMRect(x, y, width, height));
      at(page().querySelector('app-station-map')!.parentElement!, 0, 60, 1200, 700);
      at(box('Stazioni e webcam'), 10, 70, 352, 600);
      at(box('Filtri'), 372, 70, 700, 100);
      expect(covered()).toEqual({ top: 110, right: 0, bottom: 0, left: 362 });
    });

    it('closes with the X of the list, and gives the focus to the button of the map', async () => {
      await open('/?schermo=ridotto');
      document.body.append(harness.fixture.nativeElement);
      await enlarge();
      const close = named('Chiudi la mappa a schermo intero')!;
      close.focus();
      close.click();
      await settle();
      expect(address()).toBe('/?schermo=ridotto');
      expect(document.activeElement).toBe(named('Mappa a schermo intero'));
    });

    it('has both closed on a phone, and closes them for what is chosen', async () => {
      onPage(false);
      webcams.webcams.set([webcam('cogne', { name: 'Cogne', latitude: 45.6, longitude: 7.35 })]);
      await open('/');
      const list = 'Stazioni: 4 · Webcam: 1';
      expect([isOpen('Filtri'), isOpen(list)]).toEqual([false, false]);
      box('Filtri').querySelector('button')!.click();
      box(list).querySelector('button')!.click();
      await harness.fixture.whenStable();
      expect([isOpen('Filtri'), isOpen(list)]).toEqual([true, true]);
      // Closing a popover leaves them
      view.pick(null);
      await harness.fixture.whenStable();
      expect(isOpen(list)).toBe(true);
      page().querySelector<HTMLButtonElement>('app-webcam-list button')!.click();
      await harness.fixture.whenStable();
      expect(view.open).toBe('cogne');
      expect([isOpen('Filtri'), isOpen(list)]).toEqual([false, false]);
    });

    it('is the normal page when the service does not answer', async () => {
      store.stations.set(null);
      store.failed.set(true);
      await open('/');
      expect(page().querySelector('app-map-box')).toBeNull();
      expect(page().querySelector('h1')?.textContent).toContain('Stazioni meteo');
      await press('Riprova');
      expect(store.load).toHaveBeenCalledTimes(2);
    });

    it('says that the values are old there too', async () => {
      store.lastReadAt.set('2026-12-24T22:00:00Z');
      await open('/');
      expect(page().textContent).toContain('non vengono lette da ieri 23:00');
    });

    it('opens in the address, with what was being typed, and goes back to its page', async () => {
      await open('/?grandezza=neve&schermo=ridotto');
      type('cog');
      await enlarge();
      expect(address()).toBe('/?grandezza=neve&cerca=cog');
      const back = vi.spyOn(TestBed.inject(Location), 'back');
      await reduce();
      expect(back).toHaveBeenCalledOnce();
      await written();
      expect(address()).toBe('/?grandezza=neve&cerca=cog&schermo=ridotto');
      expect(named('Mappa a schermo intero')).not.toBeNull();
    });

    it('keeps the filters chosen on it, also with "back"', async () => {
      await open('/?schermo=ridotto');
      await enlarge();
      await press('Neve');
      expect(address()).toBe('/?grandezza=neve');
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate');
      TestBed.inject(Location).back();
      await settle();
      expect(onMap()).toEqual([2]);
      // Not at once: the router would not bring the page back to where it was scrolled
      expect(navigate).not.toHaveBeenCalled();
      await written();
      expect(address()).toBe('/?grandezza=neve&schermo=ridotto');
      expect(named('Mappa a schermo intero')).not.toBeNull();
    });

    it('opens so, and closes on its page', async () => {
      await open('/');
      const back = vi.spyOn(TestBed.inject(Location), 'back');
      await reduce();
      expect(back).not.toHaveBeenCalled();
      expect(address()).toBe('/?schermo=ridotto');
      expect(page().querySelector('app-map-box')).toBeNull();
    });

    it('leaves the filters when the menu asks for the plain page', async () => {
      await open('/?grandezza=neve&schermo=ridotto');
      await enlarge();
      await harness.navigateByUrl('/');
      await harness.fixture.whenStable();
      expect(names()).toHaveLength(4);
      expect(address()).toBe('/');
    });
  });

  it('hides the stations, and shows them again when a quantity is chosen', async () => {
    await open('/');
    view.pick(2);
    await harness.fixture.whenStable();
    expect(view.open).toBe(2);
    await press('Stazioni');
    expect(onMap()).toEqual([]);
    expect(names()).toEqual([]);
    expect(view.open).toBeNull();
    expect(address()).toBe('/?stazioni=no');
    // The one that was chosen already
    await press('Temperatura');
    expect(names()).toHaveLength(4);
    expect(address()).toBe('/');
  });

  it('works without the webcams, and says so', async () => {
    webcams.webcams.set(null);
    webcams.failed.set(true);
    await open('/');
    expect(onMap()).toEqual([2, 1, 3]);
    expect(page().textContent).toContain('Le webcam non sono disponibili.');
    expect([...page().querySelectorAll('button')].map((b) => b.textContent?.trim())).not.toContain(
      'Webcam',
    );
  });

  it('says that nothing matches', async () => {
    await open('/?cerca=zzz');
    expect(page().textContent).toContain('Nessuna stazione da mostrare');
  });

  it('offers to try again when the service does not answer', async () => {
    store.stations.set(null);
    store.failed.set(true);
    await open('/');
    expect(page().querySelector('app-station-map')).toBeNull();
    await press('Riprova');
    expect(store.load).toHaveBeenCalledTimes(2);
  });

  it.each([
    ['2026-12-24T22:00:00Z', 'non vengono lette da ieri 23:00'],
    [null, 'non sono ancora state lette'],
  ])('warns when the last reading is %s', async (last, text) => {
    store.lastReadAt.set(last);
    await open('/');
    expect(page().textContent).toContain(text);
  });

  it('does not warn when the reading is recent or not known', async () => {
    await open('/');
    expect(page().textContent).not.toContain('non vengono lette');
    store.lastReadAt.set(undefined);
    await harness.fixture.whenStable();
    expect(page().querySelector('app-stations-status')?.textContent?.trim()).toBe('');
  });
});
