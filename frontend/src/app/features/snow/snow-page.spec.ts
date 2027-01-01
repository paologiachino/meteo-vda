import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { station } from '../../core/fake-stations';
import { Station, StationsStore } from '../../core/stations.store';
import { SnowPage } from './snow-page';

const at = '2026-12-25T07:00:00Z';
const parameters = [{ name: 'snow_depth' as const, at }];

describe('SnowPage', () => {
  let harness: RouterTestingHarness;

  beforeEach(() => {
    const snow = (id: number, name: string, value: number, given: Partial<Station>) =>
      station(id, { name, parameters, last: { snow_depth: { value, at } }, ...given });
    const store = {
      stations: signal([
        snow(1, 'Bassa', 0, { elevation: 1500, snowChange24: 0, snowChange72: 3 }),
        snow(2, 'Alta', 125, {
          elevation: 2842,
          snowChange24: -27.4,
          snowLargestStep: 283,
        }),
        station(3, { name: 'Muta', parameters, elevation: 2100 }),
        station(4, { name: 'Senza neve', elevation: 341 }),
      ]),
      now: signal(new Date('2026-12-25T08:00:00Z')),
      lastReadAt: signal(at),
      failed: signal(false),
      load: vi.fn(),
    };
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'neve', component: SnowPage }], withComponentInputBinding()),
        { provide: StationsStore, useValue: store },
      ],
    });
  });

  const open = async (address: string) => {
    harness = await RouterTestingHarness.create(address);
  };
  const page = () => harness.routeNativeElement!;
  const rows = () =>
    [...page().querySelectorAll('tbody tr')].map((row) =>
      [...row.querySelectorAll('a, td, th > span:nth-of-type(2)')].map((e) =>
        e.textContent?.replace(/\s+/g, ' ').trim(),
      ),
    );
  const press = async (text: string) => {
    [...page().querySelectorAll('button')].find((b) => b.textContent?.trim() === text)!.click();
    await harness.fixture.whenStable();
  };

  const quota = () => page().querySelector<HTMLSelectElement>('[data-quota]')!;
  const chooseQuota = async (value: string) => {
    quota().value = value;
    quota().dispatchEvent(new Event('change'));
    await harness.fixture.whenStable();
  };

  it('compares the stations, the deepest first', async () => {
    await open('/neve');
    expect(rows()).toEqual([
      ['Alta', "Salti sospetti: 283 cm in un'ora", '125 cmoggi 8:00', '-27', 'n.d.'],
      ['Bassa', '0 cmoggi 8:00', '0', '+3'],
    ]);
    expect(page().textContent).toContain('1 stazione che misura la neve non ha un valore recente.');
    expect(page().querySelector('tbody a')?.getAttribute('href')).toBe('/stazioni/2');
  });

  it('has the order and the elevation in the address', async () => {
    await open('/neve?ordine=24h');
    expect(rows().map(([name]) => name)).toEqual(['Bassa', 'Alta']);
    await chooseQuota('2500');
    expect(TestBed.inject(Router).url).toBe('/neve?ordine=24h&quota=2500');
    expect(rows().map(([name]) => name)).toEqual(['Alta']);
    await press('Altezza');
    expect(TestBed.inject(Router).url).toBe('/neve?quota=2500');
    await chooseQuota('');
    expect(TestBed.inject(Router).url).toBe('/neve');
  });

  it('has the elevations of the other pages, those where the snow is measured', async () => {
    await open('/neve');
    expect([...quota().options].map((option) => option.textContent?.trim())).toEqual([
      'Tutte',
      '2500-3000\u00a0m',
      '2000-2500\u00a0m',
      '1500-2000\u00a0m',
    ]);
  });

  it('says that no station of the elevation has a recent measure', async () => {
    await open('/neve?quota=2000');
    expect(quota().selectedOptions[0].textContent?.trim()).toBe('2000-2500\u00a0m');
    expect(page().querySelector('table')).toBeNull();
    expect(page().textContent).toContain('Nessuna stazione con una misura recente');
  });

  it.each(['alta', '0', '4000'])('shows all of them when the address asks for %s', async (of) => {
    await open(`/neve?quota=${of}`);
    expect(rows().map(([name]) => name)).toEqual(['Alta', 'Bassa']);
    expect(quota().selectedOptions[0].textContent?.trim()).toBe('Tutte');
  });
});
