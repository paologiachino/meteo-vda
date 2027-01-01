import { Component, computed, inject, input } from '@angular/core';

import { StationsStore } from '../core/stations.store';
import { formatWhen, isOld } from './format';

/** Above the stations: that they are coming, that they did not come, or that they are not recent. */
@Component({
  selector: 'app-stations-status',
  template: `
    @if (store.failed()) {
      <div
        role="alert"
        class="mb-4 flex flex-wrap items-center gap-3 rounded-2xl border border-line bg-white p-4 text-sm"
      >
        <p>Il servizio meteo non risponde.</p>
        <button
          type="button"
          class="cursor-pointer rounded-lg border border-line px-3 py-1.5 font-medium hover:bg-pearl"
          (click)="store.load()"
        >
          Riprova
        </button>
      </div>
    } @else if (!store.stations()) {
      <p class="text-sm text-muted" role="status">Leggo le stazioni…</p>
    }
    @if (old(); as text) {
      <p class="mb-4 rounded-2xl border border-line bg-pearl p-4 text-sm">{{ text }}</p>
    }
  `,
})
export class StationsStatus {
  /** What it means for the page that nothing is read any more. */
  readonly consequence = input('i valori in grigio non sono attuali');

  protected readonly store = inject(StationsStore);
  protected readonly old = computed(() => {
    const at = this.store.lastReadAt();
    if (at === undefined) {
      return null;
    }
    if (at === null) {
      return 'Le stazioni non sono ancora state lette.';
    }
    return isOld(at, this.store.now())
      ? `Le stazioni non vengono lette da ${formatWhen(at, this.store.now())}: ${this.consequence()}.`
      : null;
  });
}
