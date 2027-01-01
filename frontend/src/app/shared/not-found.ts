import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink],
  template: `
    <h1 class="text-2xl font-semibold">Pagina non trovata</h1>
    <p class="mt-2 text-muted">L'indirizzo è sbagliato, o la pagina non c'è più.</p>
    <a routerLink="/" class="mt-4 inline-block font-medium text-coral-deep underline"
      >Vai alla mappa</a
    >
  `,
})
export class NotFound {}
