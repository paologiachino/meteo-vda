import { Component } from '@angular/core';

/** The source and its licence, on every page as it asks. */
@Component({
  selector: 'app-site-footer',
  template: `
    <footer class="border-t border-line text-xs text-muted">
      <p class="mx-auto max-w-6xl px-4 py-4 sm:px-6">
        Fonte:
        <a
          href="https://presidi2.regione.vda.it/str_dataview"
          target="_blank"
          rel="noopener"
          class="underline"
          >Regione Autonoma Valle d'Aosta, Centro Funzionale</a
        >,
        <a
          href="https://creativecommons.org/licenses/by/4.0/deed.it"
          target="_blank"
          rel="noopener"
          class="underline"
          >CC BY 4.0</a
        >. Dati non validati.
      </p>
    </footer>
  `,
})
export class SiteFooter {}
