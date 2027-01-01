import { TestBed } from '@angular/core/testing';

import { MapStyleMenu } from './map-style-menu';
import { MapStyleChoice } from './map-styles';

describe('MapStyleMenu', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => localStorage.clear());

  async function create() {
    const fixture = TestBed.createComponent(MapStyleMenu);
    await fixture.whenStable();
    const element: HTMLElement = fixture.nativeElement;
    const button = element.querySelector('button')!;
    const press = async (target: HTMLElement) => {
      target.click();
      await fixture.whenStable();
    };
    const styles = () => [...element.querySelectorAll<HTMLButtonElement>('#map-styles button')];
    return { fixture, element, button, press, styles };
  }

  it('has the five styles, and closes with the choice', async () => {
    const { button, press, styles } = await create();
    expect(styles()).toEqual([]);
    await press(button);
    expect(styles().map((s) => s.textContent?.trim())).toEqual([
      'Standard',
      'Escursioni',
      'Bici',
      'Inverno',
      'Topografica',
    ]);
    expect(styles().map((s) => s.getAttribute('aria-pressed'))).toEqual([
      'true',
      ...Array(4).fill('false'),
    ]);

    await press(styles()[3]);
    expect(TestBed.inject(MapStyleChoice).chosen()).toBe('winter');
    expect(button.getAttribute('aria-expanded')).toBe('false');
    expect(styles()).toEqual([]);
  });

  it('closes with Esc, which then goes no further', async () => {
    const { fixture, element, button, press, styles } = await create();
    const outside = vi.fn();
    element.parentElement!.addEventListener('keydown', outside);
    const escape = async () => {
      button.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await fixture.whenStable();
    };
    await press(button);
    await escape();
    expect(styles()).toEqual([]);
    expect(outside).not.toHaveBeenCalled();
    await escape();
    expect(outside).toHaveBeenCalledOnce();
  });

  it('says when the style cannot be had', async () => {
    const { fixture, element } = await create();
    expect(element.textContent).not.toContain('non disponibile');
    fixture.componentRef.setInput('failed', true);
    await fixture.whenStable();
    expect(element.querySelector('[role=status]')?.textContent).toContain('non disponibile');
  });
});
