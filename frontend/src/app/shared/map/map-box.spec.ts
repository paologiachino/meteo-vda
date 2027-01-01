import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { MapBox } from './map-box';

@Component({
  imports: [MapBox],
  template: `
    <app-map-box heading="Synthetic" [main]="true" [(open)]="open">
      <button action id="action" type="button">X</button>
      <input id="content" />
    </app-map-box>
  `,
})
class Host {
  readonly open = signal(true);
}

describe('MapBox', () => {
  it('closes from its title, and keeps what is in it', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const element: HTMLElement = fixture.nativeElement;
    const title = element.querySelector<HTMLButtonElement>('h1 button')!;
    const content = element.querySelector<HTMLInputElement>('#content')!;
    content.value = 'typed';
    expect(title.textContent?.trim()).toBe('Synthetic');
    expect(title.getAttribute('aria-expanded')).toBe('true');

    title.click();
    await fixture.whenStable();
    expect(fixture.componentInstance.open()).toBe(false);
    expect(title.getAttribute('aria-expanded')).toBe('false');
    expect(content.closest('.hidden')).not.toBeNull();
    // In sight also when it is closed
    expect(element.querySelector('#action')!.closest('.hidden')).toBeNull();

    title.click();
    await fixture.whenStable();
    expect(element.querySelector<HTMLInputElement>('#content')!.value).toBe('typed');
    expect(content.closest('.hidden')).toBeNull();
  });
});
