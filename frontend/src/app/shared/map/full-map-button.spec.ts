import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { FullMapButton } from './full-map-button';

@Component({
  imports: [FullMapButton],
  template: `
    <app-full-map-button [full]="full()" (pressed)="full.set(!full())" />
    @if (full()) {
      <button id="close" type="button" (click)="full.set(false)">X</button>
    }
    <button id="other" type="button">Other</button>
  `,
})
class Host {
  readonly full = signal(false);
}

describe('FullMapButton', () => {
  async function create() {
    const fixture = TestBed.createComponent(Host);
    document.body.append(fixture.nativeElement);
    await fixture.whenStable();
    const find = (selector: string) =>
      (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>(selector)!;
    return { fixture, find, button: find('app-full-map-button button') };
  }

  it('says what it does, and asks for it', async () => {
    const { fixture, button } = await create();
    expect(button.getAttribute('aria-label')).toBe('Mappa a schermo intero');
    button.click();
    await fixture.whenStable();
    expect(button.getAttribute('aria-label')).toBe('Riduci la mappa');
  });

  it('takes the focus of what goes away with the other layout, and no other', async () => {
    const { fixture, find, button } = await create();
    expect(document.activeElement).not.toBe(button);
    button.click();
    await fixture.whenStable();
    find('#close').focus();
    find('#close').click();
    await fixture.whenStable();
    expect(document.activeElement).toBe(button);

    find('#other').focus();
    fixture.componentInstance.full.set(true);
    await fixture.whenStable();
    expect(document.activeElement).toBe(find('#other'));
  });
});
