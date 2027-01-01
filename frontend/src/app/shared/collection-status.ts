import { Component, computed, inject } from '@angular/core';

import { CollectionStore } from '../core/collection.store';
import { formatClock, formatWhen } from './format';

/** When all the stations are read next, and the button that has them read now. */
@Component({
  selector: 'app-collection-status',
  template: `
    @if (text(); as text) {
      <div class="flex flex-wrap items-center gap-x-3 gap-y-2">
        <p role="status" id="collection-status">{{ text }}</p>
        @if (store.state()?.enabled) {
          <!-- Not disabled, which would lose the focus -->
          <button
            type="button"
            class="cursor-pointer rounded-lg border border-line bg-white px-3 py-1.5 font-medium text-navy hover:bg-pearl focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-coral aria-disabled:cursor-default aria-disabled:opacity-50"
            aria-describedby="collection-status"
            [attr.aria-disabled]="off() ? true : null"
            (click)="start()"
          >
            Leggi ora
          </button>
        }
      </div>
    }
  `,
})
export class CollectionStatus {
  protected readonly store = inject(CollectionStore);

  private readonly tooSoon = computed(() => {
    const from = this.store.state()?.can_start_at;
    return from && new Date(from) > this.store.now() ? new Date(from) : null;
  });
  protected readonly off = computed(
    () => this.store.starting() || !!this.store.state()?.running || !!this.tooSoon(),
  );
  protected readonly text = computed(() => {
    const state = this.store.state();
    if (!state) {
      return null;
    }
    if (!state.enabled) {
      return 'La lettura automatica è spenta.';
    }
    if (state.running) {
      return 'Lettura in corso, di solito ci vogliono circa 8 minuti.';
    }
    const from = this.tooSoon();
    return [
      state.next_at && `Prossima lettura: ${formatWhen(state.next_at, this.store.now())}.`,
      state.last_outcome === 'refused' &&
        "L'ultima si è fermata: il sito della Regione non rispondeva.",
      state.last_outcome === 'failed' && "L'ultima non è riuscita.",
      from && `Si può leggere di nuovo dalle ${formatClock(from)}.`,
      this.store.notStarted() && 'La lettura non è partita: riprova più tardi.',
    ]
      .filter(Boolean)
      .join(' ');
  });

  protected start(): void {
    if (!this.off()) {
      this.store.start();
    }
  }
}
