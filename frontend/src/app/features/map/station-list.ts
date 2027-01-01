import { Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';

import { StationsStore } from '../../core/stations.store';
import { formatWhen } from '../../shared/format';
import { stationPlace } from '../../shared/last-values';
import { QuantityReading } from './quantity';

/** The stations with their value, each a link to its page. */
@Component({
  selector: 'app-station-list',
  imports: [RouterLink],
  template: `
    <ul class="divide-y divide-hairline">
      @for (reading of readings(); track reading.station.id) {
        <li>
          <a
            [routerLink]="['/stazioni', reading.station.id]"
            class="flex items-center justify-between gap-3 px-3 py-2 hover:bg-pearl focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-coral"
          >
            <span class="min-w-0">
              <span class="block text-sm font-medium wrap-break-word">{{
                reading.station.name
              }}</span>
              <span class="block text-xs text-muted">{{ place(reading.station) }}</span>
            </span>
            <span class="shrink-0 text-right">
              <span
                class="inline-block rounded-full border px-2 py-0.5 text-sm font-semibold tabular-nums"
                [class]="reading.old ? 'border-line text-muted' : 'border-navy/30 text-navy'"
                [style.background-color]="reading.colour"
                >{{ reading.text }}</span
              >
              @if (reading.old) {
                <span class="block text-xs text-muted">{{ when(reading.at) }}</span>
              }
            </span>
          </a>
        </li>
      }
    </ul>
  `,
})
export class StationList {
  readonly readings = input.required<readonly QuantityReading[]>();

  private readonly now = inject(StationsStore).now;
  protected readonly when = (at: string) => formatWhen(at, this.now());
  protected readonly place = stationPlace;
}
