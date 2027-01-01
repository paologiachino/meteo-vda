import { Component, input, model } from '@angular/core';

import { ElevationSlice } from './elevation-slice';

/** The menu of the elevations, the same on every page. */
@Component({
  selector: 'app-elevation-menu',
  template: `
    <label class="flex min-w-0 items-center gap-2 text-sm">
      <span class="text-muted">Quota</span>
      <select
        data-quota
        class="min-w-0 rounded-lg border border-line bg-white px-2 py-1.5 text-sm focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-coral"
        (change)="selected.set(menu.value ? +menu.value : null)"
        #menu
      >
        <option value="" [selected]="selected() === null">Tutte</option>
        @for (slice of slices(); track slice.from) {
          <option [value]="slice.from" [selected]="slice.from === selected()">
            {{ slice.elevation }}
          </option>
        }
      </select>
    </label>
  `,
})
export class ElevationMenu {
  readonly slices = input.required<readonly ElevationSlice[]>();
  /** Where the slice chosen begins; null for all of them. */
  readonly selected = model.required<number | null>();
}
