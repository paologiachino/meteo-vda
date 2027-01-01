import {
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';

import { MeteoApi } from '../../core/meteo-api';
import { EventAmount, EventStation, NaturalEvent } from '../../core/meteo-api.types';
import { StationsStore } from '../../core/stations.store';
import { ElevationMenu } from '../../shared/elevation-menu';
import { isInSlice } from '../../shared/elevation-slice';
import { formatNumber } from '../../shared/format';
import { Sign } from '../../shared/sign';
import { StationsStatus } from '../../shared/stations-status';
import { EventAddress, findEvent, readEventAddress } from './event-address';
import { byElevation } from './event-elevation';
import { eventSign } from './event-filter';
import { EventMap } from './event-map';
import { strengths } from './event-strength';
import { amountText, eventSummary, eventTitle, eventWhen } from './event-text';
import { eventZones } from './event-zones';
import { zoneOf } from '../../shared/zones/zones';

/** Its beginning can move a little from a calculation to the next. */
const AROUND_MS = 24 * 3_600_000;

/** The absolute value of a difference, of the same hour: it goes under it. */
const UNDER: Partial<Record<EventAmount['name'], EventAmount['name']>> = {
  snow_rise: 'snow_depth',
  above_normal: 'highest_temperature',
};

/** One event: where it was, how strong at each elevation, and its stations. */
@Component({
  selector: 'app-event-page',
  imports: [ElevationMenu, EventMap, RouterLink, Sign, StationsStatus],
  templateUrl: './event-page.html',
})
export class EventPage {
  /** From the address. */
  readonly tipo = input.required<string>();
  readonly inizio = input.required<string>();
  readonly stazione = input.required<string>();
  readonly zona = input<string>();
  readonly quota = input<string>();

  protected readonly store = inject(StationsStore);
  private readonly api = inject(MeteoApi);
  private readonly router = inject(Router);
  private asking?: Subscription;

  private readonly address = computed(
    () => readEventAddress(this.tipo(), this.inizio(), this.stazione()),
    { equal: (a, b) => JSON.stringify(a) === JSON.stringify(b) },
  );
  /** Undefined until it is known; null when there is none. */
  protected readonly event = signal<NaturalEvent | null | undefined>(undefined);
  protected readonly failed = signal(false);

  protected readonly header = computed(() => {
    const event = this.event();
    return event
      ? {
          type: event.type,
          sign: eventSign(event.type),
          title: eventTitle(event),
          when: eventWhen(event, this.store.now()),
          summary: eventSummary(event),
        }
      : null;
  });
  /** Of the whole region: what can be chosen. */
  protected readonly slices = computed(() => {
    const event = this.event();
    return event ? byElevation(event) : [];
  });
  protected readonly slice = computed(
    () => this.slices().find(({ from }) => String(from) === this.quota())?.from ?? null,
  );
  /** The zones, with the stations of the elevation chosen only. */
  protected readonly map = computed(() => {
    const [event, stations, slice] = [this.event(), this.store.stations(), this.slice()];
    return event && stations
      ? eventZones(
          atSlice(event, slice),
          stations.filter(({ elevation }) => isInSlice(elevation, slice)),
        )
      : null;
  });
  protected readonly zone = computed(
    () => this.map()?.zones.find(({ address }) => address === this.zona()) ?? null,
  );
  /** The event at the stations of the zone, at every elevation. */
  private readonly inZone = computed(() => {
    const [event, zone] = [this.event()!, this.zone()];
    if (!zone) {
      return event;
    }
    const here = new Set(
      (this.store.stations() ?? [])
        .filter((station) => zoneOf(station)?.address === zone.address)
        .map(({ id }) => id),
    );
    return { ...event, stations: event.stations.filter(({ id }) => here.has(id)) };
  });
  protected readonly elevations = computed(() => byElevation(this.inZone()));
  protected readonly stations = computed(() => {
    const [event, now] = [atSlice(this.inZone(), this.slice()), this.store.now()];
    const found = strengths(event);
    const byId = new Map((this.store.stations() ?? []).map((station) => [station.id, station]));
    const spells = new Map<number, EventStation[]>();
    for (const spell of event.stations) {
      spells.set(spell.id, [...(spells.get(spell.id) ?? []), spell]);
    }
    return [...spells]
      .sort(([a], [b]) => (found.get(b) ?? 0) - (found.get(a) ?? 0))
      .map(([id, of]) => ({
        id,
        name: of[0].name,
        place: placeText(byId.get(id)?.municipality ?? null, of[0].elevation_m),
        spells: of.map((spell) => ({
          when: eventWhen({ ...spell, type: event.type, ongoing: false }, now),
          mayBeSnow: spell.may_be_snow,
          amounts: spell.amounts
            .filter(({ name }) => !isUnder(name, spell))
            .map((amount) => ({
              name: amount.name,
              text: amountText(amount),
              under: underText(amount, spell),
              when: eventWhen(
                { type: 'snowfall', start: amount.at, end: amount.at, ongoing: false },
                now,
              ),
            })),
        })),
      }));
  });
  /** Those of the zone, and of the elevation, that are not in the event. */
  protected readonly others = computed(() =>
    (this.zone()?.others ?? []).map(({ station, silent }) => ({
      id: station.id,
      name: station.name,
      place: placeText(station.municipality, station.elevation),
      says: silent ? 'nessuna misura' : "fuori dall'evento",
    })),
  );

  constructor() {
    this.store.load();
    inject(DestroyRef).onDestroy(() => this.asking?.unsubscribe());
    // Also when the stations are asked again, as in a page left open
    effect(() => {
      const address = this.address();
      this.store.now();
      untracked(() => this.load(address));
    });
  }

  protected retry(): void {
    this.load(this.address());
  }

  protected chooseZone(zona: string | null): void {
    this.choose({ zona: zona || null, quota: this.slice() });
  }

  /** Once more, and it is not chosen any more. */
  protected toggleSlice(from: number): void {
    this.chooseSlice(from === this.slice() ? null : from);
  }

  protected chooseSlice(quota: number | null): void {
    this.choose({ zona: this.zone()?.address ?? null, quota });
  }

  private choose(queryParams: { zona: string | null; quota: number | null }): void {
    void this.router.navigate([], {
      queryParams,
      // "Back" leaves the page, not the last choice; and the page stays where it is
      replaceUrl: true,
      scroll: 'manual',
    });
  }

  private load(address: EventAddress | null): void {
    // Only the last question counts
    this.asking?.unsubscribe();
    this.failed.set(false);
    if (!address) {
      this.event.set(null);
      return;
    }
    const [from, to] = [-AROUND_MS, AROUND_MS].map((ms) => new Date(address.start.getTime() + ms));
    this.asking = this.api.events(from, to).subscribe({
      next: ({ events }) => this.event.set(findEvent(events, address)),
      error: () => this.failed.set(true),
    });
  }
}

/** "Valsavarenche · 1951 m", as far as it is known. */
function placeText(municipality: string | null, elevation: number | null): string {
  return [municipality, elevation !== null && `${formatNumber(elevation, 0)}\u00a0m`]
    .filter((part) => part)
    .join(' · ');
}

/** An event at the stations of an elevation; the same when it is null. */
function atSlice(event: NaturalEvent, slice: number | null): NaturalEvent {
  return {
    ...event,
    stations: event.stations.filter(({ elevation_m }) => isInSlice(elevation_m, slice)),
  };
}

/** Whether it is told under another amount of the spell. */
function isUnder(name: EventAmount['name'], { amounts }: EventStation): boolean {
  return amounts.some((amount) => UNDER[amount.name] === name);
}

function underText({ name }: EventAmount, { amounts }: EventStation): string | null {
  const under = amounts.find((amount) => amount.name === UNDER[name]);
  return under ? amountText(under) : null;
}
