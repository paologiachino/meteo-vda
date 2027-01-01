import { NgTemplateOutlet } from '@angular/common';
import { Component, input, model } from '@angular/core';

/** A box over a large map, or a panel under it, that its title closes to leave the map free. */
@Component({
  selector: 'app-map-box',
  imports: [NgTemplateOutlet],
  host: {
    class: 'pointer-events-auto flex min-h-0 flex-col bg-white shadow-raised',
    '[class]':
      "panel() ? 'shrink-0 border-t border-line' : 'rounded-2xl border border-hairline overflow-hidden'",
  },
  template: `
    <div class="flex shrink-0 items-center">
      @if (main()) {
        <h1 class="min-w-0 flex-1 font-bold tabular-nums">
          <ng-container [ngTemplateOutlet]="toggle" />
        </h1>
      } @else {
        <h2 class="min-w-0 flex-1 font-bold tabular-nums">
          <ng-container [ngTemplateOutlet]="toggle" />
        </h2>
      }
      <!-- Beside the title, in sight also when the box is closed -->
      <ng-content select="[action]" />
    </div>
    <ng-template #toggle>
      <button
        type="button"
        class="flex w-full cursor-pointer items-center gap-2 rounded-2xl px-3 py-3 text-left focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-navy"
        [class]="panel() ? 'min-h-14 flex-row-reverse justify-end text-sm' : 'justify-between'"
        [attr.aria-expanded]="open()"
        (click)="open.set(!open())"
      >
        {{ heading() }}
        <!-- A panel opens upwards -->
        <svg
          aria-hidden="true"
          viewBox="0 0 16 16"
          class="h-3.5 w-3.5 shrink-0"
          [class.rotate-180]="open() !== panel()"
          fill="none"
        >
          <path d="m3 6 5 5 5-5" stroke="currentColor" stroke-width="2" />
        </svg>
      </button>
    </ng-template>
    <!-- Hidden and not taken away: what is written in it stays -->
    <div class="min-h-0 overflow-y-auto" [class.h-[36dvh]]="panel()" [class.hidden]="!open()">
      <ng-content />
    </div>
  `,
})
export class MapBox {
  readonly heading = input.required<string>();
  /** The title is the one of the page. */
  readonly main = input(false);
  /** Under the map, as on a phone, and not over it. */
  readonly panel = input(false);
  readonly open = model(true);
}
