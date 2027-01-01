import {
  afterRenderEffect,
  Component,
  computed,
  ElementRef,
  input,
  output,
  viewChild,
} from '@angular/core';

/** The button that makes the map as large as the window, and back: the page does it. */
@Component({
  selector: 'app-full-map-button',
  host: { class: 'block' },
  template: `
    <button
      #button
      type="button"
      class="flex h-9 w-9 cursor-pointer items-center justify-center rounded bg-white text-navy shadow-[0_0_0_2px_rgb(0_0_0/10%)] hover:bg-pearl focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-coral"
      [attr.aria-label]="label()"
      [title]="label()"
      (click)="pressed.emit()"
    >
      <svg aria-hidden="true" viewBox="0 0 20 20" class="h-5 w-5" fill="none">
        <path
          [attr.d]="
            full()
              ? 'M8 3v5H3M12 3v5h5M8 17v-5H3M12 17v-5h5'
              : 'M3 8V3h5M17 8V3h-5M3 12v5h5M17 12v5h-5'
          "
          stroke="currentColor"
          stroke-width="1.8"
          stroke-linecap="round"
          stroke-linejoin="round"
        />
      </svg>
    </button>
  `,
})
export class FullMapButton {
  /** Whether the map is as large as the window now. */
  readonly full = input.required<boolean>();
  readonly pressed = output();

  protected readonly label = computed(() =>
    this.full() ? 'Riduci la mappa' : 'Mappa a schermo intero',
  );
  private readonly button = viewChild.required<ElementRef<HTMLElement>>('button');

  constructor() {
    let last: boolean | undefined;
    afterRenderEffect(() => {
      const full = this.full();
      const changed = last !== undefined && last !== full;
      last = full;
      // What was pressed, such as the X of the list, went away with its layout
      if (changed && document.activeElement === document.body) {
        this.button().nativeElement.focus({ preventScroll: true });
      }
    });
  }
}
