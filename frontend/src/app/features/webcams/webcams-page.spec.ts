import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { framed, webcam } from '../../core/fake-webcams';
import { Webcam } from '../../core/meteo-api.types';
import { WebcamsStore } from '../../core/webcams.store';
import { WebcamsPage } from './webcams-page';

describe('WebcamsPage', () => {
  const store = {
    webcams: signal<readonly Webcam[] | null>(null),
    failed: signal(false),
    load: vi.fn(),
  };
  let fixture: ComponentFixture<WebcamsPage>;
  const page = () => fixture.nativeElement as HTMLElement;
  const cards = () => [...page().querySelectorAll('li')];
  const names = () => cards().map((card) => card.querySelector('h2')?.textContent?.trim());
  const button = (text: string, within: HTMLElement = page()) =>
    [...within.querySelectorAll('button')].find((b) => b.textContent?.trim() === text);

  beforeEach(() => {
    store.load.mockClear();
    store.failed.set(false);
    store.webcams.set([
      webcam('rhemes', { name: 'Rhêmes-Notre-Dame', elevation_m: 1725 }),
      framed('introd', { name: 'Introd' }),
      webcam('ollomont', { name: 'Ollomont', latitude: null, longitude: null }),
    ]);
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: WebcamsStore, useValue: store }],
    });
  });

  async function open() {
    fixture = TestBed.createComponent(WebcamsPage);
    await fixture.whenStable();
  }

  it('lists them by name, and says that they are not live', async () => {
    await open();
    expect(store.load).toHaveBeenCalledOnce();
    expect(names()).toEqual(['Introd', 'Ollomont', 'Rhêmes-Notre-Dame']);
    expect(cards()[2].textContent).toContain('1725 m');
    expect(cards()[1].textContent).not.toContain('null');
    expect(page().textContent).toContain('non sono in diretta');
  });

  it('has the photos at once, and a frame only when it is asked for', async () => {
    await open();
    expect(cards()[2].querySelector('img')).not.toBeNull();
    expect(page().querySelector('iframe')).toBeNull();
    expect(cards()[0].textContent).toContain('Panoramica');

    button('Mostra la webcam', cards()[0])!.click();
    await fixture.whenStable();
    expect(cards()[0].querySelector('iframe')).not.toBeNull();
    expect(button('Mostra la webcam')).toBeUndefined();
  });

  it('has the full screen for each, also before its frame is asked for', async () => {
    await open();
    const names = cards().map((card) =>
      card.querySelector('app-webcam-full-screen button')?.getAttribute('aria-label'),
    );
    expect(names).toEqual([
      'Schermo intero: Introd',
      'Schermo intero: Ollomont',
      'Schermo intero: Rhêmes-Notre-Dame',
    ]);
  });

  it('links to the map those whose position is known', async () => {
    await open();
    const links = cards().map((card) =>
      [...card.querySelectorAll('a')]
        .find((a) => a.textContent?.includes('Vedi sulla mappa'))
        ?.getAttribute('href'),
    );
    expect(links).toEqual(['/?apri=introd', undefined, '/?apri=rhemes']);
    expect(cards()[1].textContent).toContain('Posizione da confermare');
  });

  it('searches by name, whatever the accents', async () => {
    await open();
    const search = async (text: string) => {
      const input = page().querySelector('input')!;
      input.value = text;
      input.dispatchEvent(new Event('input'));
      await fixture.whenStable();
    };
    await search('rhemes');
    expect(names()).toEqual(['Rhêmes-Notre-Dame']);
    await search('zzz');
    expect(cards()).toEqual([]);
    expect(page().textContent).toContain('Nessuna webcam con questo nome.');
  });

  it('offers to try again when the service does not answer', async () => {
    store.webcams.set(null);
    store.failed.set(true);
    await open();
    button('Riprova')!.click();
    expect(store.load).toHaveBeenCalledTimes(2);
  });
});
