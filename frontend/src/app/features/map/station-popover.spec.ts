import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { station } from '../../core/fake-stations';
import { Station } from '../../core/stations.store';
import { StationPopover } from './station-popover';

describe('StationPopover', () => {
  beforeEach(() => {
    vi.useFakeTimers({ now: new Date('2026-12-25T08:00:00Z'), toFake: ['Date'] });
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
  });
  afterEach(() => vi.useRealTimers());

  async function show(given: Partial<Station>) {
    const fixture = TestBed.createComponent(StationPopover);
    fixture.componentRef.setInput('station', station(7, given));
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const text = (e: Element | null) => e?.textContent?.replace(/\s+/g, ' ').trim();
    const rows = [...element.querySelectorAll('dl > div')].map((row) => [
      text(row.querySelector('dt')),
      [...row.querySelectorAll('dd > span')].map(text).join(' '),
    ]);
    return { element, rows };
  }

  const at = '2026-12-25T07:00:00Z';

  it('has all the values with their time, and the link to the page', async () => {
    const { element, rows } = await show({
      municipality: 'Cogne',
      last: {
        temperature: { value: -2.8, at },
        humidity: { value: 82, at },
        snow_depth: { value: 0, at: '2026-12-24T22:00:00Z' },
        wind_speed: { value: 2.4, at },
        wind_direction: { value: 45, at },
        precipitation: { value: 0, at },
      },
      precipitation: { total: 5.84, hours: 23 },
    });

    expect(element.textContent).toContain('Cogne · 1500 m');
    expect(rows).toEqual([
      ['Temperatura', '-2,8 °C oggi 8:00'],
      ['Neve al suolo', '0 cm ieri 23:00'],
      ['Precipitazioni, 23 ore su 24', '5,8 mm oggi 8:00'],
      ['Vento', '9 km/h da nord-est oggi 8:00'],
      ['Umidità', '82 % oggi 8:00'],
    ]);
    expect(element.querySelector('a')?.getAttribute('href')).toBe('/stazioni/7');
  });

  it('leaves out what was not measured', async () => {
    const { element, rows } = await show({
      elevation: null,
      last: {
        precipitation: { value: 0.4, at },
        wind_speed: { value: 0, at },
        wind_direction: { value: 0, at },
      },
    });
    expect(rows).toEqual([
      ['Precipitazioni, ultima ora', '0,4 mm oggi 8:00'],
      ['Vento', '0 km/h oggi 8:00'],
    ]);
    expect(element.textContent).not.toContain('null');
  });
});
