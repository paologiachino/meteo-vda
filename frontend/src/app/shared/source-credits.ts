import { Component } from '@angular/core';

/** The source of the data and its licence, as it asks. */
@Component({
  selector: 'app-source-credits',
  template: `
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
  `,
})
export class SourceCredits {}
