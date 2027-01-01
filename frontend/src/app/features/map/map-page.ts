import { Location, NgTemplateOutlet } from '@angular/common';
import {
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';

import { StationsStore } from '../../core/stations.store';
import { WebcamsStore } from '../../core/webcams.store';
import { Choice } from '../../shared/choice';
import { ElevationMenu } from '../../shared/elevation-menu';
import { elevationSlices } from '../../shared/elevation-slice';
import { formatWhen } from '../../shared/format';
import { MapBox } from '../../shared/map/map-box';
import { Sign } from '../../shared/sign';
import { CAMERA, PIN } from '../../shared/signs';
import { SourceCredits } from '../../shared/source-credits';
import { StationsStatus } from '../../shared/stations-status';
import { zoneAt, zoneOf, ZONES } from '../../shared/zones/zones';
import { MarkerId } from './declutter';
import { compareReadings, QUANTITIES, readQuantity } from './quantity';
import { StationList } from './station-list';
import { MapMarker, Margins, StationMap } from './station-map';
import { StationPopover } from './station-popover';
import { filterStations, filterWebcams, MapQuery, readQuery, writeQuery } from './stations.filter';
import { WebcamList } from './webcam-list';
import { WebcamPopover } from './webcam-popover';

/** Milliseconds before the search, which is being typed, is written in the address. */
export const SEARCH_DELAY_MS = 300;

/** One quantity at a time and the webcams, on the map and in the list beside it: of the region, or of a zone. */
@Component({
  selector: 'app-map-page',
  imports: [
    Choice,
    ElevationMenu,
    MapBox,
    NgTemplateOutlet,
    Sign,
    SourceCredits,
    StationList,
    StationMap,
    StationPopover,
    StationsStatus,
    WebcamList,
    WebcamPopover,
  ],
  host: {
    // The frame of the site leaves it the window (app.html)
    '[attr.data-full-map]': "large() ? '' : null",
    '[class]': "large() ? 'block h-full' : ''",
  },
  templateUrl: './map-page.html',
})
export class MapPage {
  protected readonly store = inject(StationsStore);
  protected readonly webcams = inject(WebcamsStore);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly location = inject(Location);
  private readonly params = toSignal(this.route.queryParamMap, { requireSync: true });
  private writing?: ReturnType<typeof setTimeout>;
  /** The large map was opened from this page, which is then the one before in the history. */
  private opened = false;

  protected readonly quantities = QUANTITIES;
  protected readonly views = [
    { value: 'map', label: 'Cartina' },
    { value: 'zones', label: 'Zone' },
  ] as const;
  protected readonly zones = [...ZONES].sort((a, b) => a.name.localeCompare(b.name, 'it'));

  /** From the address, which follows it: a link, the menu or "back" change it too. */
  protected readonly query = signal<MapQuery>(readQuery(this.params()));

  /** What can be hidden; the webcams when they are known. */
  protected readonly layers = computed(() => [
    { name: 'stations' as const, label: 'Stazioni', sign: PIN },
    ...(this.webcams.webcams()
      ? [{ name: 'webcams' as const, label: 'Webcam', sign: CAMERA }]
      : []),
  ]);

  protected readonly heading = computed(
    () => QUANTITIES.find((q) => q.value === this.query().quantity)!.heading,
  );
  /** Of all the stations: the menu does not change with the other choices. */
  protected readonly slices = computed(() =>
    elevationSlices((this.store.stations() ?? []).map(({ elevation }) => elevation)),
  );
  /** All of them when the address asks for one without stations. */
  protected readonly slice = computed(
    () => this.slices().find(({ from }) => from === this.query().slice)?.from ?? null,
  );
  private readonly found = computed(() =>
    filterStations(this.store.stations() ?? [], { ...this.query(), slice: this.slice() }),
  );
  private readonly foundWebcams = computed(() =>
    filterWebcams(this.webcams.webcams() ?? [], { ...this.query(), slice: this.slice() }),
  );
  /** On the map those of the other zones stay: in the list, only those of the zone chosen. */
  private readonly foundHere = computed(() => {
    const { zone } = this.query();
    return this.found().filter((station) => zone === null || zoneOf(station)?.address === zone);
  });
  protected readonly webcamsHere = computed(() => {
    const { zone } = this.query();
    return this.foundWebcams().filter(
      ({ latitude, longitude }) =>
        zone === null ||
        (latitude !== null && longitude !== null && zoneAt(latitude, longitude)?.address === zone),
    );
  });
  private readonly allReadings = computed(() => {
    const { quantity } = this.query();
    return this.found()
      .map((station) => readQuantity(station, quantity, this.store.now()))
      .filter((reading) => reading !== null)
      .sort(compareReadings(quantity));
  });
  protected readonly readings = computed(() => {
    const here = new Set(this.foundHere());
    return this.allReadings().filter(({ station }) => here.has(station));
  });
  /** What the list says of its order and of who is not in it. */
  protected readonly order = computed(() =>
    this.query().quantity === 'temperature' ? 'dalla più bassa' : 'dalla più alta',
  );
  protected readonly without = computed(() => {
    const count = this.foundHere().length - this.readings().length;
    return count === 0
      ? null
      : count === 1
        ? '1 stazione non ha questa misura nelle ultime 24 ore.'
        : `${count} stazioni non hanno questa misura nelle ultime 24 ore.`;
  });
  private readonly stationMarkers = computed<MapMarker[]>(() =>
    this.allReadings().flatMap(({ station, short, text, at, old, colour }) =>
      station.latitude === null || station.longitude === null
        ? []
        : [
            {
              id: station.id,
              at: [station.longitude, station.latitude],
              short,
              label: `${station.name}: ${this.heading().toLowerCase()} ${text}, ${formatWhen(at, this.store.now())}`,
              colour,
              old,
            },
          ],
    ),
  );

  private readonly webcamMarkers = computed<MapMarker[]>(() =>
    this.foundWebcams().flatMap(({ id, name, source, latitude, longitude }) =>
      latitude === null || longitude === null
        ? []
        : [
            {
              id,
              at: [longitude, latitude],
              short: '',
              sign: CAMERA,
              label: `Webcam ${name}, ${source}`,
              colour: '',
              old: false,
            },
          ],
    ),
  );
  /** The stations first: their values have the room. */
  protected readonly markers = computed(() => [...this.stationMarkers(), ...this.webcamMarkers()]);

  /** The webcam that a link of their page asks for. */
  private readonly asked = computed(() => this.params().get('apri'));
  /** It stays when the address, which does not keep it, is written again. */
  private readonly picked = linkedSignal<string | null, MarkerId | null>({
    source: this.asked,
    computation: (asked, previous) => asked ?? previous?.value ?? null,
  });
  /** What has the popover: nothing when the filters leave it out. */
  protected readonly open = computed(() => {
    const id = this.picked();
    return this.markers().some((marker) => marker.id === id) ? id : null;
  });
  protected readonly openWebcam = computed(() =>
    this.webcams.webcams()?.find((webcam) => webcam.id === this.open()),
  );
  protected readonly openStation = computed(() =>
    this.store.stations()?.find((station) => station.id === this.open()),
  );

  /** As large as the window, when there is something to put on it. */
  protected readonly large = computed(() => this.query().full && this.store.stations() !== null);
  /** The boxes of the large map are over it; on a phone the list is under. The width of Tailwind's md. */
  protected readonly wide = signal(false);
  /** On a phone both closed at first, to leave the map free. */
  protected readonly filtersOpen = linkedSignal(() => this.large() && this.wide());
  protected readonly listOpen = linkedSignal(() => this.large() && this.wide());
  /** On a phone, always in sight under the large map. */
  protected readonly counts = computed(() => {
    const { stations, webcams } = this.query();
    return [
      ...(stations ? [`Stazioni: ${this.readings().length}`] : []),
      ...(webcams && this.webcams.webcams() ? [`Webcam: ${this.webcamsHere().length}`] : []),
    ].join(' · ');
  });
  private readonly place = viewChild<ElementRef<HTMLElement>>('place');
  private readonly filtersBox = viewChild('filtersBox', { read: ElementRef<HTMLElement> });
  private readonly listBox = viewChild('listBox', { read: ElementRef<HTMLElement> });
  /** What the boxes cover of the map now. */
  protected readonly covered = (): Margins => {
    const [map, filters, list] = [this.place(), this.filtersBox(), this.listBox()].map((box) =>
      (box?.nativeElement as HTMLElement | undefined)?.getBoundingClientRect(),
    );
    return {
      top: map && filters ? Math.max(0, filters.bottom - map.top) : 0,
      right: map && list && this.wide() ? Math.max(0, map.right - list.left) : 0,
      bottom: 0,
      left: 0,
    };
  };

  constructor() {
    const width = globalThis.matchMedia?.('(min-width: 48rem)');
    if (width) {
      const follow = () => this.wide.set(width.matches);
      follow();
      width.addEventListener('change', follow);
      inject(DestroyRef).onDestroy(() => width.removeEventListener('change', follow));
    }
    this.store.load();
    this.webcams.load();
    this.route.queryParamMap
      .pipe(takeUntilDestroyed())
      .subscribe((params) => this.follow(readQuery(params)));
    inject(DestroyRef).onDestroy(() => clearTimeout(this.writing));
  }

  protected pick(id: MarkerId | null): void {
    this.picked.set(id);
    if (id !== null && !this.wide()) {
      // The popover needs the room that they have on a phone
      this.filtersOpen.set(false);
      this.listOpen.set(false);
    }
  }

  /** From the list: on a phone the map is above it. */
  protected show(id: string): void {
    this.pick(id);
    if (!this.large()) {
      this.place()?.nativeElement.scrollIntoView({ block: 'nearest' });
    }
  }

  protected toggle(layer: 'stations' | 'webcams'): void {
    this.choose({ [layer]: !this.query()[layer] });
  }

  protected choose(change: Partial<MapQuery>): void {
    this.query.update((query) => ({ ...query, ...change }));
    clearTimeout(this.writing);
    if (change.search === undefined) {
      this.write();
    } else {
      this.writeLater();
    }
  }

  /** Makes the map as large as the window, or goes back to the page. */
  protected enlarge(): void {
    clearTimeout(this.writing);
    const query = this.query();
    if (query.full && this.opened) {
      this.location.back();
      return;
    }
    // From a link or a reload there may be no page before: then it takes its place
    this.opened = !query.full;
    this.write({ ...query, full: !query.full }, !query.full);
  }

  private follow(asked: MapQuery): void {
    const back =
      this.opened && !asked.full && this.router.currentNavigation()?.trigger === 'popstate';
    this.opened &&= asked.full;
    if (!back) {
      this.query.set(asked);
      return;
    }
    // That page has the filters of when the map was opened: those chosen since then stay
    this.query.update((query) => ({ ...query, full: false }));
    this.writeLater();
  }

  /** After the typing; or after the router, on the way back, has scrolled the page to where it was. */
  private writeLater(): void {
    clearTimeout(this.writing);
    this.writing = setTimeout(() => this.write(), SEARCH_DELAY_MS);
  }

  /** In the place of the address before: "back" leaves the page, not the last choice. */
  private write(query = this.query(), added = false): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: writeQuery(query),
      replaceUrl: !added,
      // The page stays where it is
      scroll: 'manual',
    });
  }
}
