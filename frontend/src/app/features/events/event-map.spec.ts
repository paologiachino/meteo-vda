import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { event, eventStation } from '../../core/fake-events';
import { station } from '../../core/fake-stations';
import { EventMap } from './event-map';
import { eventZones } from './event-zones';

@Component({
  imports: [EventMap],
  template: `<app-event-map
    type="snowfall"
    [zones]="zones"
    [sliced]="sliced()"
    [(selected)]="selected"
  />`,
})
class Host {
  readonly zones = eventZones(event({ stations: [eventStation(1, { snow_rise: 25 })] }), [
    station(1, { municipality: 'Cogne', elevation: 1600 }),
  ]).zones;
  readonly sliced = signal(false);
  readonly selected = signal<string | null>(null);
}

describe('EventMap', () => {
  const create = async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    const zone = (name: string) =>
      page.querySelector<SVGElement>(`[role="button"][aria-label^="${name}"]`)!;
    return { fixture, page, zone };
  };

  it('is a button for each zone, with its colour, its number and its words', async () => {
    const { page, zone } = await create();

    expect(page.querySelectorAll('[role="button"]').length).toBe(17);
    expect(zone('Cogne').getAttribute('aria-label')).toContain('fino a +25');
    expect(zone('Cogne').getAttribute('fill')).toBe('#6aabf1');
    expect([...page.querySelectorAll('text')].map((t) => t.textContent?.trim())).toEqual(['+25']);
    expect(page.textContent).toContain('20-30');
  });

  it('leaves blank the zones without stations at an elevation, which cannot be chosen', async () => {
    const { fixture, zone } = await create();
    fixture.componentInstance.sliced.set(true);
    await fixture.whenStable();

    expect(zone('Valdigne').getAttribute('aria-disabled')).toBe('true');
    expect(zone('Valdigne').getAttribute('tabindex')).toBe('-1');
    zone('Valdigne').dispatchEvent(new MouseEvent('click'));
    expect(fixture.componentInstance.selected()).toBeNull();
    expect(zone('Cogne').getAttribute('aria-disabled')).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('nessuna stazione a questa quota');
  });

  it('chooses a zone with the mouse or the keyboard, and leaves it the same way', async () => {
    const { fixture, zone } = await create();
    const { selected } = fixture.componentInstance;

    zone('Cogne').dispatchEvent(new MouseEvent('click'));
    await fixture.whenStable();
    expect(selected()).toBe('cogne');
    expect(zone('Cogne').getAttribute('aria-pressed')).toBe('true');

    const enter = new KeyboardEvent('keydown', { key: 'Enter', cancelable: true });
    zone('Valdigne').dispatchEvent(enter);
    expect(selected()).toBe('valdigne');
    const space = new KeyboardEvent('keydown', { key: ' ', cancelable: true });
    await fixture.whenStable();
    zone('Valdigne').dispatchEvent(space);
    expect(selected()).toBeNull();
    // Or the page would scroll
    expect(space.defaultPrevented).toBe(true);
  });
});
