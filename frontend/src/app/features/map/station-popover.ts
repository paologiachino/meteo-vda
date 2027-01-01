import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';

import { Station, StationsStore } from '../../core/stations.store';
import { lastValues, stationPlace } from '../../shared/last-values';

/** All that a station measured last, for its popover on the map. */
@Component({
  selector: 'app-station-popover',
  imports: [RouterLink],
  template: `
    @if (station(); as s) {
      <p class="pr-8 text-base leading-tight font-semibold wrap-break-word">{{ s.name }}</p>
      <p class="text-xs text-muted">{{ place() }}</p>
      <dl class="mt-2 divide-y divide-hairline border-y border-hairline">
        @for (row of rows(); track row.label) {
          <div class="flex items-baseline justify-between gap-3 py-1.5">
            <dt class="text-muted">{{ row.label }}</dt>
            <dd class="text-right" [class.text-muted]="row.old">
              <span class="font-semibold tabular-nums">{{ row.value }}</span>
              <span class="block text-xs text-muted">{{ row.when }}</span>
            </dd>
          </div>
        }
      </dl>
      <a
        [routerLink]="['/stazioni', s.id]"
        class="mt-2 inline-block font-medium text-coral-deep underline"
        >Apri la stazione</a
      >
    }
  `,
})
export class StationPopover {
  readonly station = input.required<Station | undefined>();
  protected readonly now = inject(StationsStore).now;

  protected readonly place = computed(() => stationPlace(this.station()!));
  protected readonly rows = computed(() => lastValues(this.station()!, this.now()));
}
