import { HttpErrorResponse } from '@angular/common/http';
import { DOCUMENT, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { fromEvent, interval, merge, Subscription } from 'rxjs';

import { MeteoApi } from './meteo-api';
import { CollectionState } from './meteo-api.types';
import { FRESH_MS, StationsStore } from './stations.store';

/** How often a reading under way is asked about, and the time of the next is looked at. */
export const WATCH_MS = 15_000;

/** When all the stations are read, for the page of the data. */
@Injectable({ providedIn: 'root' })
export class CollectionStore {
  private readonly api = inject(MeteoApi);
  private readonly document = inject(DOCUMENT);
  private readonly stations = inject(StationsStore);
  private asking?: Subscription;
  private askedAt = 0;

  /** Null until the first answer; kept when another does not come. */
  readonly state = signal<CollectionState | null>(null);
  readonly now = signal(new Date());
  readonly starting = signal(false);
  /** The last request of a person did not work. Not when it was too soon: the state says so. */
  readonly notStarted = signal(false);

  constructor() {
    this.load();
    merge(fromEvent(this.document, 'visibilitychange'), interval(WATCH_MS))
      .pipe(takeUntilDestroyed())
      .subscribe(() => {
        this.now.set(new Date());
        if (!this.document.hidden && !this.starting() && this.due()) {
          this.load();
        }
      });
  }

  /** Has all the stations read from the source now. Only when a person asks for it. */
  start(): void {
    if (this.starting()) {
      return;
    }
    this.starting.set(true);
    this.notStarted.set(false);
    // An answer of before would hide the new one
    this.asking?.unsubscribe();
    this.api.startCollection().subscribe({
      next: (state) => {
        this.starting.set(false);
        this.show(state);
      },
      error: (error: unknown) => {
        this.starting.set(false);
        this.notStarted.set(!(error instanceof HttpErrorResponse && error.status === 429));
        this.load();
      },
    });
  }

  private due(): boolean {
    const state = this.state();
    const now = Date.now();
    return (
      state?.running ||
      (!!state?.next_at && Date.parse(state.next_at) <= now) ||
      now - this.askedAt >= FRESH_MS
    );
  }

  private load(): void {
    this.askedAt = Date.now();
    this.asking?.unsubscribe();
    this.asking = this.api.collection().subscribe({
      next: (state) => this.show(state),
      // It is only a line in the page: what was known stays
      error: () => undefined,
    });
  }

  private show(state: CollectionState): void {
    const ended = this.state()?.running && !state.running;
    this.now.set(new Date());
    this.state.set(state);
    if (ended) {
      this.stations.load();
    }
  }
}
