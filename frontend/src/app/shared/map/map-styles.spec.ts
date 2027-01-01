import type { Map as MapLibreMap, StyleSpecification } from 'maplibre-gl';

import { baseStyle, firstBase, MapStyleChoice, overBase, styleSwitcher } from './map-styles';

const PROVIDED = {
  version: 8,
  name: 'Synthetic',
  center: [1, 2],
  glyphs: 'https://fonts.test/{fontstack}/{range}.pbf',
  sources: { zones: { type: 'vector', url: 'https://tiles.test/a.json' } },
  layers: [
    { id: 'background', type: 'background' },
    { id: 'zones', type: 'line', source: 'zones', 'source-layer': 'roads' },
    { id: 'off', type: 'background', layout: { visibility: 'none' } },
  ],
};
const DRAWINGS = {
  sources: { zones: { type: 'geojson', data: { type: 'FeatureCollection', features: [] } } },
  layers: [{ id: 'zones', type: 'line', source: 'zones' }],
} as Pick<StyleSpecification, 'sources' | 'layers'>;

describe('map styles', () => {
  let answer: () => Promise<Response>;
  let fetched: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    localStorage.clear();
    answer = async () => new Response(JSON.stringify(PROVIDED));
    fetched = vi.fn(() => answer());
    vi.stubGlobal('fetch', fetched);
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
  });
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
    localStorage.clear();
  });

  it('keeps the choice in the browser, and only one it knows', () => {
    expect(new MapStyleChoice().chosen()).toBe('standard');
    new MapStyleChoice().choose('winter');
    expect(new MapStyleChoice().chosen()).toBe('winter');
    new MapStyleChoice().choose('elsewhere');
    expect(new MapStyleChoice().chosen()).toBe('winter');
    localStorage.setItem('meteo-vda.map-style', 'https://elsewhere.test');
    expect(new MapStyleChoice().chosen()).toBe('standard');
  });

  it('asks nothing of a provider for the maps made of images, and gives their credit', async () => {
    for (const [id, credit] of [
      ['standard', 'openstreetmap.org/copyright'],
      ['topo', 'opentopomap.org'],
    ] as const) {
      const { sources } = await baseStyle(id);
      expect(JSON.stringify(sources)).toContain(credit);
    }
    expect(fetched).not.toHaveBeenCalled();
  });

  it('puts the drawings over the map, also when both use the same names', async () => {
    const style = overBase(await baseStyle('hiking'), DRAWINGS);
    expect(fetched.mock.calls[0][0]).toBe('https://styles.maptoolkit.org/hiking.json');
    expect(Object.keys(style.sources)).toEqual(['base:zones', 'zones']);
    // Without what the provider hides: the page shows and hides the whole map
    expect(style.layers.map((l) => l.id)).toEqual([
      'base:background',
      'base:zones',
      'base:/paler',
      'zones',
    ]);
    expect(style.layers[1]).toMatchObject({ source: 'base:zones', 'source-layer': 'roads' });
    expect(style.glyphs).toBe(PROVIDED.glyphs);
    // The camera is the page's
    expect(style.center).toBeUndefined();
  });

  it('starts with the standard map when the one chosen cannot be had', async () => {
    answer = async () => new Response('', { status: 503 });
    expect((await firstBase('hiking')).id).toBe('standard');
    answer = () => Promise.reject(new TypeError('offline'));
    expect((await firstBase('hiking')).id).toBe('standard');
  });

  describe('changing it', () => {
    function fakeMap() {
      const events = new Map<string, () => void>();
      const controls = new Set<unknown>();
      const map = {
        once: (name: string, then: () => void) => events.set(name, then),
        hasControl: (c: unknown) => controls.has(c),
        addControl: (c: unknown) => controls.add(c),
        removeControl: (c: unknown) => controls.delete(c),
        setStyle: vi.fn(),
      };
      const changing = vi.fn();
      const set = styleSwitcher(map as unknown as MapLibreMap, 'standard', DRAWINGS, changing);
      const drawn = () =>
        map.setStyle.mock.calls.map(([style]) => (style as StyleSpecification).layers[0].id);
      return { map, controls, changing, set, drawn, fire: (name: string) => events.get(name)?.() };
    }

    it('waits for the first map, and shows the logo with the maps that want it', async () => {
      const { map, controls, changing, set, fire } = fakeMap();
      expect(controls.size).toBe(0);

      const done = set('winter');
      await new Promise((r) => setTimeout(r));
      expect(map.setStyle).not.toHaveBeenCalled();
      fire('load');
      expect(await done).toBe(true);
      expect(map.setStyle).toHaveBeenCalledOnce();
      expect(changing.mock.invocationCallOrder[0]).toBeLessThan(
        map.setStyle.mock.invocationCallOrder[0],
      );
      expect(controls.size).toBe(1);

      expect(await set('topo')).toBe(true);
      expect(controls.size).toBe(0);
    });

    it('leaves the map as it is when the style does not come, and can ask again', async () => {
      const { map, controls, set, fire } = fakeMap();
      fire('load');
      answer = async () => new Response('', { status: 500 });
      expect(await set('hiking')).toBe(false);
      expect(map.setStyle).not.toHaveBeenCalled();
      expect(controls.size).toBe(0);
      expect(await set('standard')).toBe(true);

      answer = async () => new Response(JSON.stringify(PROVIDED));
      expect(await set('hiking')).toBe(true);
      expect(map.setStyle).toHaveBeenCalledOnce();
    });

    it('draws only the last one asked for, and nothing on a map that is gone', async () => {
      const { map, set, drawn, fire } = fakeMap();
      fire('load');
      await Promise.all([set('hiking'), set('topo')]);
      expect(drawn()).toEqual(['base:topo']);

      // Also when the last is the one there is already
      await Promise.all([set('hiking'), set('topo')]);
      expect(map.setStyle).toHaveBeenCalledOnce();

      fire('remove');
      await set('winter');
      expect(map.setStyle).toHaveBeenCalledOnce();
    });
  });
});
