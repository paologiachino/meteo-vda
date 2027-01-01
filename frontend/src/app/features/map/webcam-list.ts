import { Component, input, output } from '@angular/core';

import { Webcam } from '../../core/meteo-api.types';
import { formatNumber } from '../../shared/format';
import { Sign } from '../../shared/sign';
import { CAMERA } from '../../shared/signs';

/** The webcams beside the map: each opens its pin there, when it has one. */
@Component({
  selector: 'app-webcam-list',
  imports: [Sign],
  template: `
    <ul class="divide-y divide-hairline">
      @for (webcam of webcams(); track webcam.id) {
        <li>
          <button
            type="button"
            class="flex w-full cursor-pointer items-center justify-between gap-3 px-3 py-2 text-left hover:bg-pearl focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-coral disabled:cursor-default disabled:hover:bg-white"
            [disabled]="webcam.latitude === null || webcam.longitude === null"
            (click)="pick.emit(webcam.id)"
          >
            <span class="min-w-0">
              <span class="block text-sm font-medium wrap-break-word">{{ webcam.name }}</span>
              <span class="block text-xs text-muted">{{ about(webcam) }}</span>
            </span>
            <app-sign class="text-muted" [path]="camera" />
          </button>
        </li>
      }
    </ul>
  `,
})
export class WebcamList {
  readonly webcams = input.required<readonly Webcam[]>();
  readonly pick = output<string>();

  protected readonly camera = CAMERA;
  protected readonly about = ({ source, elevation_m, latitude }: Webcam) =>
    [
      source,
      ...(elevation_m === null ? [] : [`${formatNumber(elevation_m, 0)} m`]),
      ...(latitude === null ? ['posizione da confermare'] : []),
    ].join(' · ');
}
