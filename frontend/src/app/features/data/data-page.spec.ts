import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject } from 'rxjs';

import { CollectionStore } from '../../core/collection.store';
import { MeteoApi } from '../../core/meteo-api';
import { ArchiveContents, CollectionState, MeasuredParameter } from '../../core/meteo-api.types';
import { DataPage } from './data-page';

const nothing = (name: MeasuredParameter['name'], unit: string): MeasuredParameter => ({
  name,
  unit,
  stations: 0,
  measurements: 0,
  first_measured_at: null,
  last_measured_at: null,
  years: [],
});
const CONTENTS: ArchiveContents = {
  calculated_at: '2026-12-31T12:00:00+00:00',
  measured_since: '2024-12-31T00:00:00+00:00',
  stations: { active: 94, measured: 96 },
  measurements: 1_234_567,
  parameters: [
    {
      name: 'temperature',
      unit: '°C',
      stations: 90,
      measurements: 1_200_000,
      first_measured_at: '2024-12-31T00:00:00+00:00',
      last_measured_at: '2026-12-31T11:00:00+00:00',
      years: [
        { year: 2024, stations: 45, measurements: 45 * 24 },
        { year: 2026, stations: 90, measurements: 90 * 8748 * 0.75 },
      ],
    },
    nothing('snow_depth', 'cm'),
  ],
  size: {
    database_bytes: 1_310_000_000,
    measurements_bytes: 1_250_000_000,
    events_bytes: 2_400_000,
    growth_bytes_per_year: 415_000_000,
  },
};
const STATE: CollectionState = {
  enabled: true,
  running: false,
  next_at: '2026-12-31T15:15:00Z',
  can_start_at: '2026-12-31T12:15:00Z',
  last_read_at: '2026-12-31T11:23:00Z',
  last_outcome: 'done',
};

describe('DataPage', () => {
  const state = signal<CollectionState | null>(STATE);
  let asked: Subject<ArchiveContents>[];

  const create = async (contents: ArchiveContents | null = CONTENTS) => {
    asked = [];
    state.set(STATE);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: CollectionStore,
          useValue: {
            state,
            now: signal(new Date('2026-12-31T13:00:00Z')),
            starting: signal(false),
            notStarted: signal(false),
            start: vi.fn(),
          },
        },
        {
          provide: MeteoApi,
          useValue: {
            archive: () => {
              const answer = new Subject<ArchiveContents>();
              asked.push(answer);
              return answer;
            },
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(DataPage);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    const text = (of: Element | null = page) =>
      of?.textContent?.replace(/[\s\u00a0]+/g, ' ').trim() ?? '';
    const rows = (label: string) =>
      [...page.querySelectorAll(`table[aria-label="${label}"] tr`)].map((row) =>
        [...row.querySelectorAll('th, td')].map((cell) =>
          // The number and the share, each on its own
          cell.querySelector('div')
            ? [...cell.children[0].children].map((c) => text(c)).join(' | ')
            : text(cell),
        ),
      );
    /** "Name value", of a list of them. */
    const pairs = (list: string) =>
      [...page.querySelectorAll(`${list} > div`)].map((of) =>
        [...of.children].map((child) => text(child)).join(' '),
      );
    if (contents) {
      asked[0].next(contents);
      await fixture.whenStable();
    }
    return { fixture, page, text, rows, pairs };
  };

  it('says in short how much there is', async () => {
    const { pairs, text } = await create();

    expect(pairs('[data-short]')).toEqual([
      'Misure dal 31 dic 2024',
      'Stazioni 94 96 con misure',
      'Misure 1.234.567',
      'Spazio 1,3 GB',
    ]);
    expect(text()).toContain('Contate oggi 13:00');
  });

  it('has each type of value, also one that nobody measures', async () => {
    const { rows } = await create();

    expect(rows('Per tipo di valore').slice(1)).toEqual([
      ['Temperatura', '90', '31 dic 2024', 'oggi 12:00', '1.200.000'],
      ['Neve al suolo', '0', '-', '-', '0'],
    ]);
  });

  it('has a bar for each year, with the share of its hours, and the years without anything', async () => {
    const { page, rows } = await create();

    expect(rows('Profondità storica')).toEqual([
      ['Tipo di valore', '2024', '2025', '2026'],
      [
        'Temperatura',
        '45 stazioni | <1% delle ore',
        'nessuna misura',
        '90 stazioni | 75% delle ore',
      ],
      ['Neve al suolo', 'nessuna misura', 'nessuna misura', 'nessuna misura'],
    ]);
    expect(
      [...page.querySelectorAll<HTMLElement>('[data-bar]')].map((bar) => bar.style.width),
    ).toEqual(['50%', '100%']);
  });

  it('tells the space, and how it grows', async () => {
    const { pairs, text } = await create();

    expect(pairs('[aria-labelledby="space"] dl')).toEqual([
      'Misure 1,3 GB',
      'Eventi 2 MB',
      'Resto 58 MB',
    ]);
    expect(text()).toContain('circa 415 MB in un anno');
  });

  it('says that it cannot tell yet how it grows', async () => {
    const { text } = await create({
      ...CONTENTS,
      size: { ...CONTENTS.size, growth_bytes_per_year: null },
    });
    expect(text()).toContain('almeno 30 giorni');
  });

  it('has the readings and the thresholds', async () => {
    const { page, text } = await create();

    expect(text()).toContain('Ultima lettura: oggi 12:23.');
    expect(text()).toContain('Prossima lettura: oggi 16:15.');
    expect([...page.querySelectorAll('button')].map((b) => text(b))).toEqual(['Leggi ora']);
    expect(page.querySelector('a[href="/soglie"]')).not.toBeNull();
  });

  it('has them also while it counts, or if it cannot', async () => {
    const { fixture, page, text } = await create(null);
    expect(text()).toContain('Conto le misure');
    expect(text()).toContain('Leggi ora');

    asked[0].error(new Error('502'));
    await fixture.whenStable();
    expect(text(page.querySelector('[role="alert"]'))).toContain('non risponde');
    expect(text()).toContain('Leggi ora');
    page.querySelector<HTMLButtonElement>('[role="alert"] button')!.click();
    asked[1].next(CONTENTS);
    await fixture.whenStable();
    expect(page.querySelector('[role="alert"]')).toBeNull();
    expect(text()).toContain('1.234.567');
  });

  it('asks again when a reading ends, and only then', async () => {
    const { fixture, text } = await create();
    state.set({ ...STATE, running: true, next_at: null });
    await fixture.whenStable();
    expect(asked.length).toBe(1);

    state.set(STATE);
    await fixture.whenStable();
    expect(asked.length).toBe(2);
    // What was there stays meanwhile
    expect(text()).toContain('1.234.567');
  });

  it('says that there is nothing yet', async () => {
    const { text, page } = await create({
      ...CONTENTS,
      measured_since: null,
      measurements: 0,
      parameters: [nothing('temperature', '°C')],
    });
    expect(text()).toContain('Non ci sono ancora misure in archivio');
    expect(page.querySelector('table')).toBeNull();
  });
});
