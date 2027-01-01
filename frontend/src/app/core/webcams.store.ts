import { inject, Injectable, signal } from '@angular/core';
import { Subscription } from 'rxjs';

import { MeteoApi } from './meteo-api';
import { Webcam } from './meteo-api.types';

/** The list of the webcams, shared by the map and their page. It hardly changes: it is asked for once. */
@Injectable({ providedIn: 'root' })
export class WebcamsStore {
  private readonly api = inject(MeteoApi);
  private asking?: Subscription;

  /** Null until the answer. */
  readonly webcams = signal<readonly Webcam[] | null>(null);
  readonly failed = signal(false);

  /** Each page asks when it opens: nothing is done when they are there, or on their way. */
  load(): void {
    if (this.webcams() || (this.asking && !this.asking.closed)) {
      return;
    }
    this.failed.set(false);
    this.asking = this.api.webcams().subscribe({
      next: (webcams) => this.webcams.set(webcams),
      error: () => this.failed.set(true),
    });
  }
}
