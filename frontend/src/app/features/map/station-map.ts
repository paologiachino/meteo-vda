import {
  afterNextRender,
  afterRenderEffect,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  Injectable,
  input,
  model,
  output,
  signal,
  viewChild,
} from '@angular/core';
// Types only: MapLibre itself is loaded on demand
import type { GeoJSONSourceSpecification, Popup } from 'maplibre-gl';

import {
  Drawings,
  firstBase,
  isBase,
  MapStyleChoice,
  MapStyleId,
  overBase,
  styleSwitcher,
} from '../../shared/map/map-styles';
import { FullMapButton } from '../../shared/map/full-map-button';
import { MapStyleMenu } from '../../shared/map/map-style-menu';
import { loadMapLibre, mapGestures } from '../../shared/map/maplibre';
import { zoneOutline, ZONES } from '../../shared/zones/zones';
import { MarkerId, withRoom } from './declutter';

/** A button on the map: a station with its value, or a webcam with its sign. */
export interface MapMarker {
  id: MarkerId;
  at: [number, number];
  /** Written on the map, or nothing; the first markers have the room when they overlap. */
  short: string;
  /** Drawn in place of the value, in a square of 24: not a station. */
  sign?: string;
  /** What it is and what it measured, for who cannot see the map. */
  label: string;
  /** Under the value. */
  colour: string;
  old: boolean;
}

/** What covers the map at its edges, in pixels. */
export interface Margins {
  top: number;
  right: number;
  bottom: number;
  left: number;
}

/** What the map shows, and what it asks of the page. */
export interface MapView {
  markers: readonly MapMarker[];
  open: MarkerId | null;
  /** What the popover shows: the page keeps it up to date. */
  content: HTMLElement;
  /** The zones in place of the street map. */
  zones: boolean;
  /** The address of the zone chosen. */
  zone: string | null;
  /** The map is as large as the window, with boxes over it. */
  full: boolean;
  /** A marker was pressed; null, the one that is open. */
  pick: (id: MarkerId | null) => void;
  /** The map beside the markers was pressed, in a zone when they are shown. */
  press: (zone: string | null) => void;
}

export interface StationMapHandle {
  show(view: MapView): void;
  /** Changes the map under the values; false when that style cannot be had. */
  setStyle(id: MapStyleId): Promise<boolean>;
  remove(): void;
}

/** The whole region. */
const REGION: [[number, number], [number, number]] = [
  [6.79, 45.46],
  [7.95, 45.99],
];
const zoneSource = (): GeoJSONSourceSpecification => ({
  type: 'geojson',
  data: {
    type: 'FeatureCollection',
    features: ZONES.map((zone) => ({
      type: 'Feature',
      properties: { address: zone.address, name: zone.name },
      geometry: { type: 'Polygon', coordinates: [zoneOutline(zone)] },
    })),
  },
  attribution:
    'Confini semplificati da <a href="https://www.istat.it/">Istat</a>, CC BY 4.0, e Copernicus EU-DEM',
});
/** pearl-deep: the pins, light or dark, stand out on it. */
const ZONE = '#e9e4d8';
const ZONE_LAYERS = ['zones', 'zone-borders', 'zone-chosen'];
/** What is over the map: the zones, hidden at first. */
const zoneDrawings = (): Drawings => ({
  sources: { zones: zoneSource() },
  layers: [
    {
      id: 'zones',
      type: 'fill',
      source: 'zones',
      layout: { visibility: 'none' },
      paint: { 'fill-color': ZONE },
    },
    {
      id: 'zone-borders',
      type: 'line',
      source: 'zones',
      layout: { visibility: 'none', 'line-join': 'round' },
      paint: { 'line-color': '#6b6558', 'line-width': 1 },
    },
    {
      id: 'zone-chosen',
      type: 'line',
      source: 'zones',
      filter: ['==', ['get', 'address'], ''],
      layout: { visibility: 'none', 'line-join': 'round' },
      paint: { 'line-color': '#ff5a4e', 'line-width': 4 },
    },
  ],
});
/** Room around the popover: on the right the buttons of the map, below its credits. */
const POPOVER_MARGIN = { top: 8, right: 56, bottom: 8, left: 8 };
const NOTHING: Margins = { top: 0, right: 0, bottom: 0, left: 0 };
/** Around the region when the map opens. */
const REGION_MARGIN = 8;
/** Less than this left free, and the region takes the whole map, under what is over it. */
const ROOM = 160;

/** Around the region, in the part of the map that nothing covers. */
function regionPadding({ clientWidth, clientHeight }: HTMLElement, covered: Margins): Margins {
  const { top, right, bottom, left } = covered;
  const enough = clientWidth - left - right >= ROOM && clientHeight - top - bottom >= ROOM;
  const over = enough ? covered : NOTHING;
  return {
    top: over.top + REGION_MARGIN,
    right: over.right + REGION_MARGIN,
    bottom: over.bottom + REGION_MARGIN,
    left: over.left + REGION_MARGIN,
  };
}

/** MapLibre behind a service, so that the tests need no WebGL. */
@Injectable({ providedIn: 'root' })
export class StationMapRenderer {
  /**
   * Draws the map in the element; null when the browser cannot show it. `covered` says what is over
   * it now.
   */
  async render(
    element: HTMLElement,
    style: MapStyleId,
    covered: () => Margins,
  ): Promise<StationMapHandle | null> {
    const [maplibre, first] = await Promise.all([loadMapLibre(), firstBase(style)]);
    const drawings = zoneDrawings();
    const gestures = mapGestures();
    let map: InstanceType<typeof maplibre.Map>;
    try {
      map = new maplibre.Map({
        container: element,
        bounds: REGION,
        fitBoundsOptions: { padding: regionPadding(element, covered()) },
        ...gestures,
        locale: { ...gestures.locale, 'Map.Title': 'Mappa delle stazioni e delle webcam' },
        dragRotate: false,
        pitchWithRotate: false,
        // Never collapsed to an "i" button: the credits stay visible
        attributionControl: { compact: false },
        style: overBase(first.base, drawings),
      });
    } catch (error) {
      // No WebGL in this browser: MapLibre cannot create its context
      console.error('The map cannot be created', error);
      return null;
    }
    map.touchZoomRotate.disableRotation();
    map.keyboard.disableRotation();
    map.addControl(new maplibre.NavigationControl({ showCompass: false }), 'top-right');

    let drawn: readonly MapMarker[] = [];
    const placed = new Map<
      MarkerId,
      { remove: () => void; button: HTMLButtonElement; text: HTMLElement }
    >();
    let popover: { id: MarkerId; popup: Popup } | null = null;
    let pick: MapView['pick'] = () => undefined;
    let press: MapView['press'] = () => undefined;

    /** The last asked for: nothing can be changed before the style is ready. */
    let wanted: Pick<MapView, 'zones' | 'zone'> = { zones: false, zone: null };
    let ready = false;
    const drawZones = () => {
      // The logo of the map goes with it (styles.css)
      map.getContainer().classList.toggle('without-base', wanted.zones);
      if (!ready) {
        return;
      }
      const shown = (is: boolean) => (is ? 'visible' : 'none');
      const base = map.getLayersOrder().filter(isBase);
      base.forEach((id) => map.setLayoutProperty(id, 'visibility', shown(!wanted.zones)));
      ZONE_LAYERS.forEach((id) => map.setLayoutProperty(id, 'visibility', shown(wanted.zones)));
      map.setFilter('zone-chosen', ['==', ['get', 'address'], wanted.zone ?? '']);
    };
    map.on('style.load', () => {
      ready = true;
      drawZones();
    });
    const setStyle = styleSwitcher(map, first.id, drawings, () => (ready = false));
    map.on('click', ({ point }) => {
      const [zone] = ready ? map.queryRenderedFeatures(point, { layers: ['zones'] }) : [];
      press(zone ? String(zone.properties['address']) : null);
    });
    // Their names, which there is no room to write under the pins
    const canvas = map.getCanvas();
    map.on('mousemove', 'zones', ({ features }) => {
      canvas.style.cursor = 'pointer';
      canvas.title = String(features?.[0]?.properties['name'] ?? '');
    });
    map.on('mouseleave', 'zones', () => {
      canvas.style.cursor = '';
      canvas.title = '';
    });

    /** The values that have room, the others as dots. */
    const makeRoom = () => {
      const free = withRoom(
        drawn.map(({ id, at, short, sign }) => ({
          id,
          ...map.project(at),
          width: sign ? 24 : 14 + short.length * 7,
        })),
      );
      for (const { id, short, sign } of drawn) {
        const { button, text } = placed.get(id)!;
        const value = free.has(id);
        text.replaceChildren(...(!value ? [] : sign ? [drawing(sign)] : [short]));
        text.classList.toggle('px-1.5', value && !sign);
        text.classList.toggle('w-6', value && !!sign);
        text.classList.toggle('h-6', value);
        text.classList.toggle('h-3', !value);
        text.classList.toggle('w-3', !value);
        // A webcam never covers the dot of a station
        button.style.zIndex = value ? '2' : sign ? '0' : '1';
      }
    };
    // The distances on the screen change with the zoom only
    map.on('zoomend', makeRoom);

    const drawMarkers = (markers: readonly MapMarker[], open: MarkerId | null) => {
      if (JSON.stringify(markers) === JSON.stringify(drawn)) {
        return;
      }
      drawn = markers;
      const focused = [...placed].find(([, { button }]) => button === document.activeElement)?.[0];
      placed.forEach((marker) => marker.remove());
      placed.clear();
      for (const { id, at, label, sign, colour, old } of markers) {
        const button = document.createElement('button');
        button.type = 'button';
        // 24 pixels to press also when only the dot is seen
        button.className =
          'group flex min-h-6 min-w-6 cursor-pointer items-center justify-center outline-none';
        button.setAttribute('aria-label', label);
        button.setAttribute('aria-expanded', String(id === open));
        const text = document.createElement('span');
        text.className = `flex items-center justify-center border font-sans text-xs font-semibold tabular-nums shadow-sm group-hover:border-coral group-focus-visible:outline-2 group-focus-visible:outline-offset-2 group-focus-visible:outline-coral group-aria-expanded:border-coral group-aria-expanded:ring-2 group-aria-expanded:ring-coral ${
          sign
            ? 'rounded-md border-white bg-navy text-white'
            : `rounded-full ${old ? 'border-muted text-muted' : 'border-navy text-navy'}`
        }`;
        text.style.backgroundColor = colour;
        button.append(text);
        button.addEventListener('click', (event) => {
          // Not a click on the map under it
          event.stopPropagation();
          pick(popover?.id === id ? null : id);
        });
        const marker = new maplibre.Marker({ element: button }).setLngLat(at).addTo(map);
        placed.set(id, { remove: () => marker.remove(), button, text });
      }
      if (focused !== undefined) {
        placed.get(focused)?.button.focus({ preventScroll: true });
      }
      makeRoom();
    };

    /** Moves the map as little as needed for the whole popover to be seen. */
    const showPopover = (popup: Popup) => {
      const box = popup.getElement().getBoundingClientRect();
      const frame = map.getContainer().getBoundingClientRect();
      const over = (before: number, after: number) => (before < 0 ? before : Math.max(0, after));
      const boxes = covered();
      const top = POPOVER_MARGIN.top + boxes.top;
      const right = POPOVER_MARGIN.right + boxes.right;
      const left = POPOVER_MARGIN.left + boxes.left;
      // As high as the credits are: some styles have a logo over them
      const credits = map
        .getContainer()
        .querySelector<HTMLElement>('.maplibregl-ctrl-bottom-right');
      const bottom = POPOVER_MARGIN.bottom + Math.max(boxes.bottom, credits?.offsetHeight ?? 0);
      const x = over(box.left - frame.left - left, box.right - frame.right + right);
      const y = over(box.top - frame.top - top, box.bottom - frame.bottom + bottom);
      if (x !== 0 || y !== 0) {
        map.panBy([x, y]);
      }
    };

    // As large as the window, or back, or a panel under it: the popover stays in sight
    const keepInSight = () => popover && showPopover(popover.popup);
    map.on('resize', () => {
      // While the map moves the popover is not yet where it goes
      if (map.isMoving()) {
        map.once('moveend', keepInSight);
      } else {
        keepInSight();
      }
    });

    /** From the middle of the map to the middle of the part that nothing covers. */
    const middle = () => {
      const { top, right, bottom, left } = covered();
      return { x: (left - right) / 2, y: (top - bottom) / 2 };
    };
    let large: boolean | null = null;
    /** How far what was in the middle is from it, for the boxes of the large map. */
    let moved = { x: 0, y: 0 };
    const enlarge = (full: boolean) => {
      if (full === large) {
        return;
      }
      const before = moved;
      moved = full ? middle() : { x: 0, y: 0 };
      // The first time the region is already where it is seen
      if (large !== null) {
        map.resize();
        map.panBy([before.x - moved.x, before.y - moved.y], { duration: 0 });
        keepInSight();
      }
      large = full;
    };

    const drawPopover = (id: MarkerId | null, content: HTMLElement) => {
      const opened = drawn.find((marker) => marker.id === id);
      if (popover?.id === opened?.id) {
        return;
      }
      const last = popover;
      popover = null;
      if (last) {
        // What had it can be gone already, with what the popover showed
        const { activeElement } = document;
        const hadFocus = activeElement === document.body || content.contains(activeElement);
        last.popup.remove();
        const button = placed.get(last.id)?.button;
        button?.setAttribute('aria-expanded', 'false');
        if (hadFocus && !opened) {
          button?.focus({ preventScroll: true });
        }
      }
      if (opened) {
        const popup = new maplibre.Popup({
          // Over the markers and the zoom buttons
          className: 'z-3',
          closeButton: false,
          closeOnClick: false,
          focusAfterOpen: false,
          maxWidth: 'none',
          offset: 14,
        })
          .setLngLat(opened.at)
          .setDOMContent(content)
          .addTo(map);
        popover = { id: opened.id, popup };
        placed.get(opened.id)?.button.setAttribute('aria-expanded', 'true');
        content.focus({ preventScroll: true });
        showPopover(popup);
      }
    };

    return {
      show: (view) => {
        ({ pick, press } = view);
        if (view.zones !== wanted.zones || view.zone !== wanted.zone) {
          wanted = { zones: view.zones, zone: view.zone };
          drawZones();
        }
        enlarge(view.full);
        drawMarkers(view.markers, view.open);
        drawPopover(view.open, view.content);
      },
      setStyle,
      remove: () => map.remove(),
    };
  }
}

/** As app-sign draws it. */
function drawing(path: string): SVGElement {
  const NAMESPACE = 'http://www.w3.org/2000/svg';
  const svg = document.createElementNS(NAMESPACE, 'svg');
  svg.setAttribute('viewBox', '0 0 24 24');
  svg.setAttribute('class', 'h-4 w-4');
  svg.setAttribute('fill', 'none');
  svg.setAttribute('aria-hidden', 'true');
  const line = document.createElementNS(NAMESPACE, 'path');
  line.setAttribute('d', path);
  line.setAttribute('stroke', 'currentColor');
  line.setAttribute('stroke-width', '2');
  line.setAttribute('stroke-linejoin', 'round');
  svg.append(line);
  return svg;
}

/** The map of the stations and the webcams; what its popover shows is this component's content. */
@Component({
  selector: 'app-station-map',
  imports: [FullMapButton, MapStyleMenu],
  host: { class: 'block', '(keydown.escape)': 'open.set(null)' },
  template: `<div
    class="relative h-full w-full overflow-hidden"
    [class]="full() ? '' : 'rounded-2xl border border-line'"
  >
    <div #map class="h-full w-full"></div>
    @if (drawn()) {
      <!-- Under the buttons of the zoom, which are 10 px from the edges and 36 px high (styles.css).
           What the styles open is over the boxes of the large map -->
      <div
        class="pointer-events-none absolute top-2.5 right-[calc(var(--map-right,0px)+0.625rem)] flex flex-col gap-2 pt-20 *:pointer-events-auto"
        [class]="full() ? 'z-5' : 'z-3'"
      >
        @if (!zones()) {
          <app-map-style-menu [failed]="styleFailed()" />
        }
        <app-full-map-button [full]="full()" (pressed)="enlarge.emit()" />
      </div>
    }
    <!-- The renderer moves the inner one into the popover -->
    <div class="hidden">
      <div
        #popover
        tabindex="-1"
        role="group"
        [attr.aria-label]="openLabel()"
        class="relative max-h-80 w-64 overflow-y-auto font-sans text-sm text-navy outline-none"
      >
        <ng-content />
        <button
          type="button"
          aria-label="Chiudi"
          class="absolute top-0 right-0 flex h-8 w-8 cursor-pointer items-center justify-center rounded-lg hover:bg-pearl focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-navy"
          (click)="open.set(null)"
        >
          <svg aria-hidden="true" viewBox="0 0 16 16" class="h-4 w-4" fill="none">
            <path d="m4 4 8 8M12 4l-8 8" stroke="currentColor" stroke-width="1.8" />
          </svg>
        </button>
      </div>
    </div>
    @if (problem(); as text) {
      <p
        class="absolute inset-0 flex items-center justify-center bg-pearl p-4 text-center text-sm text-muted"
      >
        {{ text }}
      </p>
    }
  </div>`,
})
export class StationMap {
  readonly markers = input.required<readonly MapMarker[]>();
  /** The marker whose popover is open. */
  readonly open = model<MarkerId | null>(null);
  /** The zones in place of the street map. */
  readonly zones = input(false);
  /** The address of the zone chosen. */
  readonly zone = model<string | null>(null);
  /** As large as the window: the page makes the room. */
  readonly full = input(false);
  /** What is over the map at its edges now. */
  readonly covered = input<() => Margins>(() => NOTHING);
  /** The button of the large map was pressed: to open it, or to go back. */
  readonly enlarge = output();
  protected readonly openLabel = computed(
    () => this.markers().find((marker) => marker.id === this.open())?.label,
  );
  protected readonly problem = signal<string | null>(null);
  /** The style chosen could not be loaded: the map is still the one before. */
  protected readonly styleFailed = signal(false);

  private readonly element = viewChild.required<ElementRef<HTMLElement>>('map');
  private readonly popover = viewChild.required<ElementRef<HTMLElement>>('popover');
  private readonly renderer = inject(StationMapRenderer);
  private readonly style = inject(MapStyleChoice).chosen;
  private readonly handle = signal<StationMapHandle | null>(null);
  protected readonly drawn = computed(() => this.handle() !== null);

  constructor() {
    let destroyed = false;
    inject(DestroyRef).onDestroy(() => {
      destroyed = true;
      this.handle()?.remove();
    });
    // After the first render: the map needs its element in the page, with a size
    afterNextRender(async () => {
      let handle: StationMapHandle | null;
      try {
        handle = await this.renderer.render(this.element().nativeElement, this.style(), () =>
          this.covered()(),
        );
      } catch (error) {
        // Offline, or a deploy removed the map's chunk
        console.error('The map could not be loaded', error);
        this.problem.set('Non è stato possibile caricare la mappa. L’elenco funziona lo stesso.');
        return;
      }
      if (destroyed) {
        // The page was left while the map was loading
        handle?.remove();
        return;
      }
      this.handle.set(handle);
      if (!handle) {
        this.problem.set('Il browser non riesce a mostrare la mappa. L’elenco funziona lo stesso.');
      }
    });
    let asked = 0;
    effect(async () => {
      const style = this.style();
      const handle = this.handle();
      const request = ++asked;
      const done = (await handle?.setStyle(style)) ?? true;
      // Of a choice already changed, nothing to say
      if (request === asked) {
        this.styleFailed.set(!done);
      }
    });
    // After the render: the popover is placed by the size of what it shows
    afterRenderEffect(() => {
      this.handle()?.show({
        markers: this.markers(),
        open: this.open(),
        content: this.popover().nativeElement,
        zones: this.zones(),
        zone: this.zone(),
        full: this.full(),
        pick: (id) => this.open.set(id),
        press: (zone) => this.press(zone),
      });
    });
  }

  /** Closes the popover, and chooses the zone; the one already chosen is left, but not to close a popover. */
  private press(zone: string | null): void {
    const closes = this.open() !== null;
    this.open.set(null);
    if (zone !== null && zone !== this.zone()) {
      this.zone.set(zone);
    } else if (zone !== null && !closes) {
      this.zone.set(null);
    }
  }
}
