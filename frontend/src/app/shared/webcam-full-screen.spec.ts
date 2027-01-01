import { TestBed } from '@angular/core/testing';

import { framed, webcam } from '../core/fake-webcams';
import { Webcam } from '../core/meteo-api.types';
import { WebcamFullScreen } from './webcam-full-screen';

describe('WebcamFullScreen', () => {
  beforeEach(() => {
    // jsdom does not open dialogs over the page
    HTMLDialogElement.prototype.showModal = function () {
      this.open = true;
    };
    HTMLDialogElement.prototype.close = function () {
      this.open = false;
      this.dispatchEvent(new Event('close'));
    };
  });

  async function show(given: Webcam) {
    const fixture = TestBed.createComponent(WebcamFullScreen);
    fixture.componentRef.setInput('webcam', given);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const press = async (name: string) => {
      [...element.querySelectorAll('button')]
        .find((b) => (b.getAttribute('aria-label') ?? b.textContent?.trim()) === name)!
        .click();
      await fixture.whenStable();
    };
    return { fixture, element, press, dialog: () => element.querySelector('dialog') };
  }

  it.each([
    ['photo', webcam('cogne', { name: 'Cogne' }), 'img'],
    ['frame', framed('introd', { name: 'Introd' }), 'iframe'],
  ])('opens the %s over the page, loaded only then, and closes', async (_, given, what) => {
    const { element, press, dialog } = await show(given);
    expect(element.querySelector(what)).toBeNull();

    await press('Schermo intero: ' + given.name);
    expect(dialog()?.open).toBe(true);
    expect(dialog()?.getAttribute('aria-label')).toBe('Webcam ' + given.name);
    expect(dialog()?.querySelector(what)).not.toBeNull();
    expect(dialog()?.querySelector(`a[href="${given.page_url}"]`)?.textContent).toBe(given.source);

    await press('Chiudi');
    expect(dialog()).toBeNull();
  });

  it('keeps Esc for itself: what is under it stays open', async () => {
    const { fixture, element, press, dialog } = await show(webcam('cogne'));
    const outside = vi.fn();
    element.parentElement!.addEventListener('keydown', outside);
    const escape = (within: Element) =>
      within
        .querySelector('button')!
        .dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await press('Schermo intero: Webcam cogne');
    escape(dialog()!);
    expect(outside).not.toHaveBeenCalled();

    // What the browser does with it
    dialog()!.close();
    await fixture.whenStable();
    expect(dialog()).toBeNull();
    escape(element);
    expect(outside).toHaveBeenCalledOnce();
  });
});
