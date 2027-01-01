import { Component, input, output } from '@angular/core';

import { Sign } from './sign';

/** A row of buttons, one chosen: the page says which. On a narrow page they wrap. */
@Component({
  selector: 'app-choice',
  imports: [Sign],
  template: `
    <div role="group" class="flex flex-wrap gap-2" [attr.aria-label]="label()">
      @for (option of options(); track option.value) {
        <button
          type="button"
          class="flex cursor-pointer items-center gap-1.5 rounded-lg border px-3 py-1.5 text-sm font-medium focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-coral"
          [class]="
            option.value === selected()
              ? 'border-navy bg-navy text-white'
              : 'border-line bg-white text-navy hover:bg-pearl'
          "
          [attr.aria-pressed]="option.value === selected()"
          (click)="selectedChange.emit(option.value)"
        >
          @if (option.sign; as sign) {
            <app-sign [path]="sign" />
          }
          {{ option.label }}
        </button>
      }
    </div>
  `,
})
export class Choice<T extends string> {
  /** What is being chosen, for who does not see the row. */
  readonly label = input.required<string>();
  readonly options = input.required<readonly { value: T; label: string; sign?: string }[]>();
  /** Null when none is. */
  readonly selected = input.required<T | null>();
  readonly selectedChange = output<T>();
}
