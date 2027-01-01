import { TestBed } from '@angular/core/testing';

import { framed, webcam } from '../core/fake-webcams';
import { Webcam } from '../core/meteo-api.types';
import { WebcamPhoto } from './webcam-photo';

describe('WebcamPhoto', () => {
  beforeEach(() => vi.useFakeTimers({ now: new Date('2027-01-01T12:00:00Z'), toFake: ['Date'] }));
  afterEach(() => vi.useRealTimers());

  async function show(given: Webcam) {
    const fixture = TestBed.createComponent(WebcamPhoto);
    fixture.componentRef.setInput('webcam', given);
    await fixture.whenStable();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  it('asks for the photo of these ten minutes, not for the one the browser kept', async () => {
    const { element } = await show(webcam('cogne', { name: 'Cogne' }));
    const photo = element.querySelector('img')!;
    const tenMinutes = Date.parse('2027-01-01T12:00:00Z') / 600_000;
    expect(photo.src).toBe(`https://www.lovevda.it/cogne.jpg?${tenMinutes}`);
    expect(photo.alt).toBe('Webcam Cogne');
  });

  it('names the source, with the link to its page', async () => {
    const { element } = await show(webcam('cogne'));
    const link = element.querySelector('figcaption a')!;
    expect(link.textContent).toBe('LoveVda');
    expect(link.getAttribute('href')).toBe('https://www.lovevda.it/webcam');
  });

  it('says that the photo does not load, until there is another webcam', async () => {
    const { fixture, element } = await show(webcam('cogne'));
    element.querySelector('img')!.dispatchEvent(new Event('error'));
    await fixture.whenStable();
    expect(element.querySelector('img')).toBeNull();
    expect(element.textContent).toContain('La foto non si carica');
    expect(element.querySelector('figcaption a')).not.toBeNull();

    fixture.componentRef.setInput('webcam', webcam('pila'));
    await fixture.whenStable();
    expect(element.querySelector('img')).not.toBeNull();
  });

  it('shows the frame of Panoramica, which cannot take the page away', async () => {
    const { element } = await show(framed('rhemes', { name: 'Val di Rhêmes' }));
    const frame = element.querySelector('iframe')!;
    expect(frame.src).toBe('https://live.panoramica.it/rhemes/?share=1');
    expect(frame.title).toBe('Webcam Val di Rhêmes');
    expect(frame.getAttribute('loading')).toBe('lazy');
    expect(frame.getAttribute('sandbox')).toBe('allow-scripts allow-same-origin allow-popups');
  });

  it('shows the frame of Panomax, a site for each webcam', async () => {
    const embed_url = 'https://lathuile.panomax.com/chazdura';
    const { element } = await show(framed('chazdura', { embed_url }));
    expect(element.querySelector('iframe')?.src).toBe(embed_url);
  });

  it.each([
    'https://altrove.it/',
    'https://live.panoramica.it.altrove.it/',
    'https://rhemesnd.panomax.com.altrove.it/',
    'https://altrove.it/rhemesnd.panomax.com/',
    'https://altronome-panomax.com/',
    'http://rhemesnd.panomax.com/',
    'javascript:alert(1)',
  ])('does not frame %s', async (embed_url) => {
    const { element } = await show(framed('x', { embed_url }));
    expect(element.querySelector('iframe')).toBeNull();
    expect(element.textContent).toContain('La foto non si carica');
  });
});
