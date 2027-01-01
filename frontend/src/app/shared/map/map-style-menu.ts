import { Component, ElementRef, inject, input, signal, viewChild } from '@angular/core';

import { MAP_STYLES, MapStyleChoice, MapStyleId } from './map-styles';

/** The button with the styles of the map, under those of its zoom; what it opens is beside them. */
@Component({
  selector: 'app-map-style-menu',
  host: {
    // MapLibre's own are 10 px from the edges, each 36 px high (styles.css)
    class: 'pointer-events-none absolute top-2.5 right-2.5 z-3 block pt-20 *:pointer-events-auto',
    '(keydown.escape)': 'escape($event)',
  },
  template: `
    <button
      #button
      type="button"
      aria-label="Stile della mappa"
      title="Stile della mappa"
      aria-controls="map-styles"
      class="flex h-9 w-9 cursor-pointer items-center justify-center rounded bg-white text-navy shadow-[0_0_0_2px_rgb(0_0_0/10%)] hover:bg-pearl focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-coral"
      [attr.aria-expanded]="open()"
      (click)="open.set(!open())"
    >
      <!-- Sheets one over the other -->
      <svg aria-hidden="true" viewBox="0 0 20 20" class="h-5 w-5" fill="none">
        <path
          d="m10 2.5 7.500 4-7.500 4-7.500-4zM2.500 10l7.500 4 7.500-4M2.500 13.500l7.500 4 7.500-4"
          stroke="currentColor"
          stroke-width="1.6"
          stroke-linejoin="round"
          stroke-linecap="round"
        />
      </svg>
    </button>
    <!-- Touches go through it -->
    <p
      role="status"
      class="!pointer-events-none absolute top-0 right-full mr-2 w-max max-w-60 rounded-lg bg-white px-3 py-1.5 text-sm text-navy shadow empty:hidden"
    >
      @if (failed() && !open()) {
        Stile non disponibile in questo momento.
      }
    </p>
    @if (open()) {
      <div
        id="map-styles"
        role="group"
        aria-label="Stile della mappa"
        class="absolute top-0 right-full z-4 mr-2 w-44 overflow-y-auto rounded-xl bg-white p-2 text-sm text-navy shadow-lg"
      >
        @for (style of styles; track style.id) {
          <button
            type="button"
            class="flex w-full cursor-pointer items-center justify-between gap-2 rounded-lg px-2.5 py-2 text-left hover:bg-pearl focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-navy"
            [class.font-bold]="style.id === choice.chosen()"
            [attr.aria-pressed]="style.id === choice.chosen()"
            (click)="choose(style.id)"
          >
            {{ style.label }}
            @if (style.id === choice.chosen()) {
              <svg aria-hidden="true" viewBox="0 0 16 16" class="h-4 w-4" fill="none">
                <path d="m3 8.500 3.500 3.500L13 4.500" stroke="currentColor" stroke-width="2" />
              </svg>
            }
          </button>
        }
      </div>
    }
  `,
})
export class MapStyleMenu {
  /** Whether the style chosen could not be loaded: the map is still the one before. */
  readonly failed = input(false);

  protected readonly choice = inject(MapStyleChoice);
  protected readonly open = signal(false);
  protected readonly styles = MAP_STYLES;
  private readonly button = viewChild.required<ElementRef<HTMLElement>>('button');

  protected choose(id: MapStyleId): void {
    this.choice.choose(id);
    this.close();
  }

  protected escape(event: Event): void {
    if (this.open()) {
      event.stopPropagation();
      this.close();
    }
  }

  private close(): void {
    this.open.set(false);
    this.button().nativeElement.focus();
  }
}
