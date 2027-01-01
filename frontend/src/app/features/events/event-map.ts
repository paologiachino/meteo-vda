import { Component, computed, input, model } from '@angular/core';

import { EventType } from '../../core/meteo-api.types';
import { stepLabels, STRENGTH } from './event-strength';
import { EventZone } from './event-zones';

/** The region in zones, darker where an event was stronger. Each zone can be chosen. */
@Component({
  selector: 'app-event-map',
  template: `
    <svg viewBox="-5 -5 651 430" class="block h-auto w-full" role="group" aria-label="Zone">
      <defs>
        <pattern
          id="nobody"
          width="7"
          height="7"
          patternUnits="userSpaceOnUse"
          patternTransform="rotate(45)"
        >
          <rect width="7" height="7" class="fill-paper" />
          <path d="M0 0V7" class="stroke-pearl-deep" stroke-width="4" />
        </pattern>
      </defs>
      @for (zone of zones(); track zone.address) {
        <polygon
          role="button"
          [attr.tabindex]="isBlank(zone) ? -1 : 0"
          class="stroke-white outline-none focus-visible:stroke-coral"
          [class]="isBlank(zone) ? '' : 'cursor-pointer hover:opacity-85'"
          stroke-width="2.5"
          stroke-linejoin="round"
          [attr.points]="zone.corners"
          [attr.fill]="fill(zone)"
          [attr.aria-label]="zone.label"
          [attr.aria-pressed]="zone.address === selected()"
          [attr.aria-disabled]="isBlank(zone) || null"
          (click)="choose(zone)"
          (keydown.enter)="choose(zone)"
          (keydown.space)="$event.preventDefault(); choose(zone)"
        />
      }
      <g class="pointer-events-none" fill="none" stroke-linejoin="round" aria-hidden="true">
        <!-- Where the colours are the same, or none -->
        @for (zone of zones(); track zone.address) {
          <polygon class="stroke-muted" stroke-width="0.7" [attr.points]="zone.corners" />
        }
        @if (chosen(); as corners) {
          <polygon class="stroke-coral" stroke-width="5" [attr.points]="corners" />
        }
        @for (zone of numbered(); track zone.address) {
          <text
            text-anchor="middle"
            dominant-baseline="central"
            class="text-[23px] font-semibold sm:text-[17px]"
            stroke-width="4"
            paint-order="stroke"
            [attr.x]="zone.middle[0]"
            [attr.y]="zone.middle[1]"
            [attr.fill]="zone.dark ? '#ffffff' : '#151b2c'"
            [attr.stroke]="zone.colour"
          >
            {{ zone.short }}
          </text>
        }
      </g>
    </svg>
    <ul class="mt-3 flex flex-wrap gap-x-4 gap-y-1.5 text-xs">
      @for (step of legend(); track step.label) {
        <li class="flex items-center gap-1.5">
          <span class="h-3.5 w-3.5 rounded" [style.background]="step.colour"></span>{{ step.label }}
        </li>
      }
      <li class="flex items-center gap-1.5">
        <span class="h-3.5 w-3.5 rounded border border-line bg-pearl"></span>fuori dall'evento
      </li>
      <li class="flex items-center gap-1.5">
        @if (sliced()) {
          <span class="h-3.5 w-3.5 rounded border border-line bg-white"></span>nessuna stazione a
          questa quota
        } @else {
          <span
            class="h-3.5 w-3.5 rounded bg-[repeating-linear-gradient(45deg,var(--color-paper)_0_2px,var(--color-pearl-deep)_2px_5px)]"
          ></span
          >nessuna stazione
        }
      </li>
    </ul>
  `,
})
export class EventMap {
  readonly type = input.required<EventType>();
  readonly zones = input.required<readonly EventZone[]>();
  /** Of one elevation: a zone without stations there is left blank, and cannot be chosen. */
  readonly sliced = input(false);
  /** The address of the zone chosen. */
  readonly selected = model<string | null>(null);

  protected readonly numbered = computed(() => this.zones().filter(({ short }) => short !== null));
  protected readonly chosen = computed(
    () => this.zones().find(({ address }) => address === this.selected())?.corners,
  );
  protected readonly legend = computed(() =>
    stepLabels(this.type()).map((label, i) => ({
      label,
      colour: STRENGTH[this.type()].colours[i],
    })),
  );

  protected isBlank(zone: EventZone): boolean {
    return this.sliced() && zone.state === 'none';
  }

  protected fill(zone: EventZone): string {
    return (
      zone.colour ??
      (zone.state === 'out' ? '#f4f1ea' : this.isBlank(zone) ? '#ffffff' : 'url(#nobody)')
    );
  }

  /** Once more, and it is not chosen any more. */
  protected choose(zone: EventZone): void {
    if (!this.isBlank(zone)) {
      this.selected.set(zone.address === this.selected() ? null : zone.address);
    }
  }
}
