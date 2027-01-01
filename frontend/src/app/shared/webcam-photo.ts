import { Component, computed, inject, input, linkedSignal } from '@angular/core';
import { DomSanitizer } from '@angular/platform-browser';

import { Webcam } from '../core/meteo-api.types';

/** The only sites whose pages are shown inside these; each webcam of Panomax has one of its own. */
const FRAMES = /^https:\/\/(live\.panoramica\.it|[a-z0-9-]+\.panomax\.com)\//;
/** How often the address of a photo changes: its source lets the browser keep it for a week. */
const FRESH_MS = 10 * 60_000;

/** What a webcam sees, loaded from its source, which is always named under it; beside that, what is put in here. */
@Component({
  selector: 'app-webcam-photo',
  host: { class: 'block' },
  template: `
    <figure [class]="full() ? 'flex h-full flex-col' : ''">
      @if (photo(); as address) {
        <a
          [href]="address"
          target="_blank"
          rel="noopener"
          class="block overflow-hidden rounded-lg focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-coral"
          [class]="full() ? 'min-h-0 flex-1' : 'bg-pearl'"
        >
          <!-- Its room is kept while it loads: the popover of the map is placed by it -->
          <img
            [src]="address"
            [alt]="'Webcam ' + webcam().name"
            loading="lazy"
            class="w-full"
            [class]="full() ? 'h-full object-contain' : 'aspect-4/3 object-cover'"
            (error)="failed.set(true)"
          />
        </a>
      } @else if (frame(); as address) {
        <!-- It cannot open itself in place of this page -->
        <iframe
          [src]="address"
          [title]="'Webcam ' + webcam().name"
          loading="lazy"
          sandbox="allow-scripts allow-same-origin allow-popups"
          referrerpolicy="strict-origin-when-cross-origin"
          class="w-full rounded-lg bg-pearl"
          [class]="full() ? 'min-h-0 flex-1' : size() === 'large' ? 'h-96' : 'h-60'"
        ></iframe>
      } @else {
        <p class="rounded-lg bg-pearl px-3 py-6 text-center text-sm text-muted">
          La foto non si carica: prova sul sito della fonte.
        </p>
      }
      <figcaption
        class="mt-1 flex flex-wrap items-center justify-between gap-x-3 text-xs"
        [class]="full() ? 'text-white' : 'text-muted'"
      >
        <span
          >Fonte:
          <a
            [href]="webcam().page_url"
            target="_blank"
            rel="noopener"
            class="font-medium underline"
            [class]="full() ? '' : 'text-coral-deep'"
            >{{ webcam().source }}</a
          ></span
        >
        <ng-content />
      </figcaption>
    </figure>
  `,
})
export class WebcamPhoto {
  readonly webcam = input.required<Webcam>();
  /** More room for what is shown in a frame, which has bars of its own. */
  readonly size = input<'small' | 'large' | 'full'>('small');
  /** As large as what it is in, which is dark. */
  protected readonly full = computed(() => this.size() === 'full');

  private readonly sanitizer = inject(DomSanitizer);
  protected readonly failed = linkedSignal({ source: this.webcam, computation: () => false });
  protected readonly photo = computed(() => {
    const { image_url } = this.webcam();
    return image_url && !this.failed() ? `${image_url}?${Math.floor(Date.now() / FRESH_MS)}` : null;
  });
  protected readonly frame = computed(() => {
    const { embed_url } = this.webcam();
    return embed_url && FRAMES.test(embed_url)
      ? this.sanitizer.bypassSecurityTrustResourceUrl(embed_url)
      : null;
  });
}
