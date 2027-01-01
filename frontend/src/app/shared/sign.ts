import { Component, input } from '@angular/core';

/** A small drawing in lines of the colour of the text, always next to its name. */
@Component({
  selector: 'app-sign',
  host: { class: 'block h-5 w-5 shrink-0', 'aria-hidden': 'true' },
  template: `
    <svg viewBox="0 0 24 24" class="h-full w-full overflow-visible" fill="none">
      <path
        [attr.d]="path()"
        stroke="currentColor"
        stroke-width="1.5"
        stroke-linecap="round"
        stroke-linejoin="round"
      />
    </svg>
  `,
})
export class Sign {
  /** In a square of 24. */
  readonly path = input.required<string>();
}
