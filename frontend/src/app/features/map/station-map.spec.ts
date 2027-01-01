import { TestBed } from '@angular/core/testing';

import { MapStyleChoice } from '../../shared/map/map-styles';
import { MapMarker, MapView, StationMap, StationMapRenderer } from './station-map';

const MARKERS: MapMarker[] = [
  { id: 1, at: [7.3, 45.7], short: '3', label: 'Uno: 3 °C', colour: '#fff', old: false },
];

describe('StationMap', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => localStorage.clear());

  async function create(render: (element: unknown, style: unknown) => Promise<unknown>) {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    TestBed.configureTestingModule({
      providers: [{ provide: StationMapRenderer, useValue: { render } }],
    });
    const fixture = TestBed.createComponent(StationMap);
    fixture.componentRef.setInput('markers', MARKERS);
    await fixture.whenStable();
    return fixture;
  }

  function fakeHandle() {
    const shown: MapView[] = [];
    return {
      shown,
      show: (view: MapView) => shown.push(view),
      setStyle: vi.fn(async () => true),
      remove: vi.fn(),
    };
  }

  it('shows the markers, and opens the one that is picked', async () => {
    const handle = fakeHandle();
    const fixture = await create(async () => handle);
    expect(handle.shown.at(-1)).toMatchObject({ markers: MARKERS, open: null });

    handle.shown.at(-1)!.pick(1);
    await fixture.whenStable();
    const last = handle.shown.at(-1)!;
    expect(last.open).toBe(1);
    expect(last.content.getAttribute('aria-label')).toBe('Uno: 3 °C');
  });

  it('chooses the zone pressed, and leaves it when it is pressed again', async () => {
    const handle = fakeHandle();
    const fixture = await create(async () => handle);
    fixture.componentRef.setInput('zones', true);
    const press = async (zone: string | null) => {
      handle.shown.at(-1)!.press(zone);
      await fixture.whenStable();
      const { zones, zone: chosen, open } = handle.shown.at(-1)!;
      return [zones, chosen, open];
    };
    expect(await press('cogne')).toEqual([true, 'cogne', null]);
    // Out of every zone
    expect(await press(null)).toEqual([true, 'cogne', null]);

    // With a popover open, the same zone only closes it
    fixture.componentInstance.open.set(1);
    expect(await press('cogne')).toEqual([true, 'cogne', null]);
    expect(await press('cogne')).toEqual([true, null, null]);

    fixture.componentInstance.open.set(1);
    expect(await press('valdigne')).toEqual([true, 'valdigne', null]);
  });

  it('closes the popover with its button and with Esc', async () => {
    const handle = fakeHandle();
    const fixture = await create(async () => handle);
    const close = [
      () => handle.shown.at(-1)!.content.querySelector('button')!.click(),
      () => fixture.nativeElement.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' })),
    ];
    for (const act of close) {
      fixture.componentInstance.open.set(1);
      await fixture.whenStable();
      act();
      expect(fixture.componentInstance.open()).toBeNull();
    }
  });

  it.each([
    ['cannot be shown', async () => null, 'Il browser non riesce'],
    ['cannot be loaded', () => Promise.reject(new Error('offline')), 'Non è stato possibile'],
  ])('says when the map %s', async (_, render, text) => {
    const fixture = await create(render);
    expect(fixture.nativeElement.textContent).toContain(text);
  });

  it('starts with the style chosen, and changes it', async () => {
    localStorage.setItem('meteo-vda.map-style', 'topo');
    const handle = fakeHandle();
    const render = vi.fn(async () => handle);
    const fixture = await create(render);
    expect(render).toHaveBeenCalledWith(expect.anything(), 'topo', expect.any(Function));
    TestBed.inject(MapStyleChoice).choose('winter');
    await fixture.whenStable();
    expect(handle.setStyle).toHaveBeenLastCalledWith('winter');
  });

  it('says that a style cannot be had, until another is, and asks again for the same', async () => {
    const handle = fakeHandle();
    handle.setStyle.mockResolvedValue(false);
    const fixture = await create(async () => handle);
    const choice = TestBed.inject(MapStyleChoice);
    const choose = async (id: string) => {
      handle.setStyle.mockClear();
      choice.choose(id);
      await fixture.whenStable();
      expect(handle.setStyle).toHaveBeenCalledOnce();
      return fixture.nativeElement.textContent.includes('Stile non disponibile');
    };
    expect(await choose('hiking')).toBe(true);
    expect(await choose('hiking')).toBe(true);
    handle.setStyle.mockResolvedValue(true);
    expect(await choose('hiking')).toBe(false);
  });

  it('has the menu of the styles only where there is a map under the values', async () => {
    const menu = (fixture: { nativeElement: HTMLElement }) =>
      fixture.nativeElement.querySelector('app-map-style-menu');
    const fixture = await create(async () => fakeHandle());
    expect(menu(fixture)).not.toBeNull();
    fixture.componentRef.setInput('zones', true);
    await fixture.whenStable();
    expect(menu(fixture)).toBeNull();

    TestBed.resetTestingModule();
    expect(menu(await create(async () => null))).toBeNull();
  });

  it('has the button of the large map with the zones too', async () => {
    const button = (fixture: { nativeElement: HTMLElement }) =>
      fixture.nativeElement.querySelector<HTMLButtonElement>('app-full-map-button button');
    const fixture = await create(async () => fakeHandle());
    const asked = vi.fn();
    fixture.componentInstance.enlarge.subscribe(asked);
    fixture.componentRef.setInput('zones', true);
    await fixture.whenStable();
    button(fixture)!.click();
    expect(asked).toHaveBeenCalledOnce();
  });

  it('tells the map when it is large, and has no button without a map', async () => {
    const button = (fixture: { nativeElement: HTMLElement }) =>
      fixture.nativeElement.querySelector('app-full-map-button button');
    const handle = fakeHandle();
    const fixture = await create(async () => handle);
    expect(handle.shown.at(-1)!.full).toBe(false);
    fixture.componentRef.setInput('full', true);
    await fixture.whenStable();
    expect(handle.shown.at(-1)!.full).toBe(true);

    TestBed.resetTestingModule();
    expect(button(await create(async () => null))).toBeNull();
  });

  it('asks each time what is over the map at its edges', async () => {
    const render = vi.fn<(...args: unknown[]) => Promise<unknown>>(async () => fakeHandle());
    const fixture = await create(render);
    const covered = render.mock.calls[0][2] as () => unknown;
    expect(covered()).toEqual({ top: 0, right: 0, bottom: 0, left: 0 });
    const margins = { top: 50, right: 300, bottom: 0, left: 0 };
    fixture.componentRef.setInput('covered', () => margins);
    expect(covered()).toEqual(margins);
  });

  it('removes the map with the page, also when it comes late', async () => {
    const handle = fakeHandle();
    (await create(async () => handle)).destroy();
    expect(handle.remove).toHaveBeenCalledOnce();

    TestBed.resetTestingModule();
    const late = fakeHandle();
    let arrive!: (handle: unknown) => void;
    const fixture = await create(() => new Promise((resolve) => (arrive = resolve)));
    fixture.destroy();
    arrive(late);
    await Promise.resolve();
    expect(late.remove).toHaveBeenCalledOnce();
    expect(late.shown).toEqual([]);
  });
});
