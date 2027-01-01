import { Routes } from '@angular/router';

import type { ThresholdsPage } from './features/thresholds/thresholds-page';

/** Each page is loaded when it is opened: the map and the charts are heavy. */
export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: 'Mappa',
    loadComponent: () => import('./features/map/map-page').then((m) => m.MapPage),
  },
  {
    path: 'stazioni/:id',
    title: 'Stazione',
    loadComponent: () => import('./features/station/station-page').then((m) => m.StationPage),
  },
  {
    path: 'neve',
    title: 'Neve',
    loadComponent: () => import('./features/snow/snow-page').then((m) => m.SnowPage),
  },
  {
    path: 'webcam',
    title: 'Webcam',
    loadComponent: () => import('./features/webcams/webcams-page').then((m) => m.WebcamsPage),
  },
  {
    path: 'eventi',
    title: 'Eventi',
    loadComponent: () => import('./features/events/events-page').then((m) => m.EventsPage),
  },
  {
    path: 'eventi/:tipo/:inizio/:stazione',
    title: 'Evento',
    loadComponent: () => import('./features/events/event-page').then((m) => m.EventPage),
  },
  {
    path: 'dati',
    title: 'Dati',
    loadComponent: () => import('./features/data/data-page').then((m) => m.DataPage),
  },
  {
    path: 'soglie',
    title: 'Soglie',
    loadComponent: () =>
      import('./features/thresholds/thresholds-page').then((m) => m.ThresholdsPage),
    canDeactivate: [(page: ThresholdsPage) => page.canLeave()],
  },
  {
    path: '**',
    title: 'Pagina non trovata',
    loadComponent: () => import('./shared/not-found').then((m) => m.NotFound),
  },
];
