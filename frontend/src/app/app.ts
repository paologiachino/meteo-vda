import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { SiteFooter } from './shared/site-footer';

/** The frame of every page: name and menu, the page, the source of the data. */
@Component({
  selector: 'app-root',
  imports: [RouterLink, RouterLinkActive, RouterOutlet, SiteFooter],
  templateUrl: './app.html',
})
export class App {
  protected readonly pages = [
    { path: '/', name: 'Mappa' },
    { path: '/neve', name: 'Neve' },
    { path: '/webcam', name: 'Webcam' },
    { path: '/eventi', name: 'Eventi' },
    { path: '/dati', name: 'Dati' },
  ];
}
