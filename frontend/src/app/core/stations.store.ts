import { DOCUMENT, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, forkJoin, fromEvent, interval, map, merge, of, Subscription } from 'rxjs';

import { MeteoApi } from './meteo-api';
import { LatestConditions, Parameter, StationInfo } from './meteo-api.types';

/** A station with what it measured last. What it did not measure is absent or null, never 0. */
export interface Station {
  id: number;
  name: string;
  municipality: string | null;
  latitude: number | null;
  longitude: number | null;
  elevation: number | null;
  /** What it measures, or did, and when it did last. */
  parameters: readonly { name: Parameter; at: string }[];
  last: Partial<Record<Parameter, { value: number; at: string }>>;
  /** The total of the last 24 hours, and how many of them were measured. */
  precipitation: { total: number; hours: number } | null;
  snowChange24: number | null;
  snowChange72: number | null;
  /** The largest jump of the sensor in the last 72 hours, when there was one. */
  snowJump: number | null;
}

/** A page left open asks the archive again after this long, when it is seen. */
export const FRESH_MS = 10 * 60_000;

/** All the stations, shared by the map and the snow page. */
@Injectable({ providedIn: 'root' })
export class StationsStore {
  private readonly api = inject(MeteoApi);
  private readonly document = inject(DOCUMENT);
  private asking?: Subscription;

  /** Null until the first answer; kept while they are asked again. */
  readonly stations = signal<readonly Station[] | null>(null);
  /** When the source was last read: null for never, undefined when it is not known. */
  readonly lastReadAt = signal<string | null | undefined>(undefined);
  readonly loading = signal(false);
  readonly failed = signal(false);
  /** To tell "today" and what is old: it moves with the readings, or a page left open would lie. */
  readonly now = signal(new Date());

  constructor() {
    merge(fromEvent(this.document, 'visibilitychange'), interval(60_000))
      .pipe(takeUntilDestroyed())
      .subscribe(() => {
        const due = Date.now() - this.now().getTime() >= FRESH_MS;
        if (due && this.asking && !this.document.hidden) {
          this.load();
        }
      });
  }

  /** Each page asks when it opens: the answer comes from the archive, never from the source. */
  load(): void {
    this.asking?.unsubscribe();
    this.now.set(new Date());
    this.loading.set(true);
    this.failed.set(false);
    this.asking = forkJoin({
      infos: this.api.stations(),
      latest: this.api.latest(),
      // Only for the notice: without it the values, which have their time, are shown all the same
      lastReadAt: this.api.health().pipe(
        map((health) => health.last_read_at),
        catchError(() => of(undefined)),
      ),
    }).subscribe({
      next: ({ infos, latest, lastReadAt }) => {
        const byId = new Map(latest.map((conditions) => [conditions.id, conditions]));
        this.stations.set(infos.map((info) => join(info, byId.get(info.id))));
        this.lastReadAt.set(lastReadAt);
        this.loading.set(false);
      },
      error: () => {
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }
}

function join(info: StationInfo, latest: LatestConditions | undefined): Station {
  const rain = latest?.precipitation_24_hours;
  return {
    id: info.id,
    name: info.name,
    municipality: info.municipality,
    latitude: info.latitude,
    longitude: info.longitude,
    elevation: info.elevation_m,
    parameters: info.parameters.map(({ name, last_measured_at }) => ({
      name,
      at: last_measured_at,
    })),
    last: Object.fromEntries(
      (latest?.values ?? []).map(({ name, value, at }) => [name, { value, at }]),
    ),
    precipitation: rain ? { total: rain.total, hours: rain.hours } : null,
    snowChange24: latest?.snow_change_24_hours ?? null,
    snowChange72: latest?.snow_change_72_hours ?? null,
    snowJump: latest?.snow_suspicious_jump_72_hours ?? null,
  };
}
