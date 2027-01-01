import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { WebcamsStore } from '../../core/webcams.store';
import { matches } from '../../shared/search';
import { WebcamFullScreen } from '../../shared/webcam-full-screen';
import { WebcamPhoto } from '../../shared/webcam-photo';

/** All the webcams, with what they see. */
@Component({
  selector: 'app-webcams-page',
  imports: [RouterLink, WebcamFullScreen, WebcamPhoto],
  templateUrl: './webcams-page.html',
})
export class WebcamsPage {
  protected readonly store = inject(WebcamsStore);

  protected readonly search = signal('');
  protected readonly found = computed(() =>
    (this.store.webcams() ?? [])
      .filter(({ name }) => matches(name, this.search().trim()))
      .sort((a, b) => a.name.localeCompare(b.name, 'it')),
  );
  /** The frames asked for: each is a whole page of its source, too heavy to load them all. */
  private readonly shown = signal<ReadonlySet<string>>(new Set());

  constructor() {
    this.store.load();
  }

  protected isShown({ id, embed_url }: { id: string; embed_url: string | null }): boolean {
    return embed_url === null || this.shown().has(id);
  }

  protected show(id: string): void {
    this.shown.update((shown) => new Set(shown).add(id));
  }
}
