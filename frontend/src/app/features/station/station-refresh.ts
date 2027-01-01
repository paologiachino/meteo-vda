import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, input, linkedSignal, output } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { MeteoApi } from '../../core/meteo-api';
import { formatWhen } from '../../shared/format';

/** The button that has the station read from the source now: only when a person presses it. */
@Component({
  selector: 'app-station-refresh',
  template: `
    <div class="flex flex-wrap items-center gap-x-3 gap-y-1">
      <!-- Not disabled, which would lose the focus -->
      <button
        type="button"
        class="cursor-pointer rounded-lg border border-line bg-white px-3 py-1.5 text-sm font-medium hover:bg-pearl focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-coral aria-disabled:opacity-50"
        [attr.aria-disabled]="state().reading ? true : null"
        (click)="read()"
      >
        {{ state().reading ? 'Aggiornamento…' : 'Aggiorna' }}
      </button>
      <p role="status" class="text-sm text-muted">{{ state().outcome }}</p>
    </div>
  `,
})
export class StationRefresh {
  readonly station = input.required<number>();
  /** The archive may have something new. */
  readonly updated = output<void>();

  private readonly api = inject(MeteoApi);
  private readonly destroyRef = inject(DestroyRef);
  /** Of this station: another one begins anew. */
  protected readonly state = linkedSignal<number, { reading: boolean; outcome: string }>({
    source: this.station,
    computation: () => ({ reading: false, outcome: '' }),
  });

  protected read(): void {
    if (this.state().reading) {
      return;
    }
    const station = this.station();
    this.state.set({ reading: true, outcome: '' });
    const end = (outcome: string) => {
      if (station === this.station()) {
        this.state.set({ reading: false, outcome });
      }
    };
    this.api
      .read(station)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ read, read_at }) => {
          end(
            read
              ? 'Aggiornata.'
              : `Già aggiornata: ${formatWhen(read_at)}. Si può una volta all'ora.`,
          );
          // Also when it was not read now: that can have been after the page was opened
          this.updated.emit();
        },
        error: (error: unknown) => {
          const status = error instanceof HttpErrorResponse ? error.status : 0;
          end(
            status === 429
              ? "Troppi aggiornamenti nell'ultima ora: riprova più tardi."
              : status === 503
                ? 'La Regione ora non risponde, o la stanno già leggendo: riprova più tardi.'
                : 'Non aggiornata: riprova più tardi.',
          );
        },
      });
  }
}
