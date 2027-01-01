import { Component, input } from '@angular/core';

import { Webcam } from '../../core/meteo-api.types';
import { WebcamFullScreen } from '../../shared/webcam-full-screen';
import { WebcamPhoto } from '../../shared/webcam-photo';

/** What a webcam sees, for its popover on the map. */
@Component({
  selector: 'app-webcam-popover',
  imports: [WebcamFullScreen, WebcamPhoto],
  template: `
    @if (webcam(); as w) {
      <p class="mb-2 pr-8 text-base leading-tight font-semibold wrap-break-word">{{ w.name }}</p>
      <app-webcam-photo [webcam]="w"><app-webcam-full-screen [webcam]="w" /></app-webcam-photo>
    }
  `,
})
export class WebcamPopover {
  readonly webcam = input.required<Webcam | undefined>();
}
