import { Component } from '@angular/core';

import { SourceCredits } from './source-credits';

/** The source and its licence, on every page; the large map has them in its list. */
@Component({
  selector: 'app-site-footer',
  imports: [SourceCredits],
  template: `
    <footer class="border-t border-line text-xs text-muted">
      <p class="mx-auto max-w-6xl px-4 py-4 sm:px-6"><app-source-credits /></p>
    </footer>
  `,
})
export class SiteFooter {}
