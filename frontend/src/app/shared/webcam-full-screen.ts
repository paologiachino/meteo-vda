import { Component, effect, ElementRef, input, signal, viewChild } from '@angular/core';

import { Webcam } from '../core/meteo-api.types';
import { WebcamPhoto } from './webcam-photo';

/**
 * The button that shows a webcam as large as the window, over the page. The browser's own dialog:
 * it keeps the focus inside, closes with Esc and gives the focus back.
 */
@Component({
  selector: 'app-webcam-full-screen',
  imports: [WebcamPhoto],
  // The Esc that closes it is not for what is under it, such as the popover of the map
  host: { class: 'block shrink-0', '(keydown.escape)': 'open() && $event.stopPropagation()' },
  template: `
    <button
      type="button"
      class="flex min-h-6 cursor-pointer items-center gap-1 rounded text-xs font-medium text-coral-deep underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-coral"
      [attr.aria-label]="'Schermo intero: ' + webcam().name"
      (click)="open.set(true)"
    >
      <svg aria-hidden="true" viewBox="0 0 16 16" class="h-3.5 w-3.5" fill="none">
        <path d="M2 6V2h4M10 2h4v4M14 10v4h-4M6 14H2v-4" stroke="currentColor" stroke-width="1.8" />
      </svg>
      Schermo intero
    </button>
    @if (open()) {
      <dialog
        #dialog
        class="m-0 h-dvh max-h-none w-screen max-w-none bg-navy text-white backdrop:bg-navy"
        [attr.aria-label]="'Webcam ' + webcam().name"
        (close)="open.set(false)"
      >
        <div class="flex h-full flex-col px-3 pb-3">
          <div class="flex items-center justify-between gap-3 py-2">
            <p class="min-w-0 text-base font-semibold wrap-break-word">{{ webcam().name }}</p>
            <button
              type="button"
              autofocus
              aria-label="Chiudi"
              class="flex h-10 w-10 shrink-0 cursor-pointer items-center justify-center rounded-lg hover:bg-white/10 focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-white"
              (click)="dialog.close()"
            >
              <svg aria-hidden="true" viewBox="0 0 16 16" class="h-5 w-5" fill="none">
                <path d="m3 3 10 10M13 3 3 13" stroke="currentColor" stroke-width="1.8" />
              </svg>
            </button>
          </div>
          <app-webcam-photo class="min-h-0 flex-1" [webcam]="webcam()" size="full" />
        </div>
      </dialog>
    }
  `,
})
export class WebcamFullScreen {
  readonly webcam = input.required<Webcam>();

  protected readonly open = signal(false);
  private readonly dialog = viewChild<ElementRef<HTMLDialogElement>>('dialog');

  constructor() {
    effect(() => this.dialog()?.nativeElement.showModal());
  }
}
