import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { CollectionStore } from '../core/collection.store';
import { CollectionState } from '../core/meteo-api.types';
import { CollectionStatus } from './collection-status';

const STATE: CollectionState = {
  enabled: true,
  running: false,
  next_at: '2026-12-31T15:15:00Z',
  can_start_at: '2026-12-31T12:15:00Z',
  last_read_at: '2026-12-31T11:23:00Z',
  last_outcome: 'partial',
};

describe('CollectionStatus', () => {
  const store = {
    state: signal<CollectionState | null>(null),
    now: signal(new Date()),
    starting: signal(false),
    notStarted: signal(false),
    start: vi.fn(),
  };

  async function show(state: Partial<CollectionState> | null, now = '2026-12-31T13:00:00Z') {
    store.state.set(state && { ...STATE, ...state });
    store.now.set(new Date(now));
    TestBed.configureTestingModule({
      providers: [{ provide: CollectionStore, useValue: store }],
    });
    const fixture = TestBed.createComponent(CollectionStatus);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const button = element.querySelector('button');
    return {
      fixture,
      button,
      text: element.querySelector('p')?.textContent.replace(/\s+/g, ' ').trim() ?? '',
      off: button?.getAttribute('aria-disabled') === 'true',
    };
  }

  beforeEach(() => {
    store.start.mockClear();
    store.starting.set(false);
    store.notStarted.set(false);
  });

  it.each([
    ['the next time', {}, 'Prossima lettura: oggi 16:15.', false],
    ['tomorrow', { next_at: '2026-12-31T23:30:00Z' }, 'Prossima lettura: domani 0:30.', false],
    [
      'too soon',
      { can_start_at: '2026-12-31T13:15:00Z' },
      'Prossima lettura: oggi 16:15. Si può leggere di nuovo dalle 14:15.',
      true,
    ],
    [
      'under way',
      { running: true, next_at: null, last_outcome: null },
      'Lettura in corso, di solito ci vogliono circa 8 minuti.',
      true,
    ],
    [
      'refused',
      { last_outcome: 'refused' as const },
      "Prossima lettura: oggi 16:15. L'ultima si è fermata: il sito della Regione non rispondeva.",
      false,
    ],
    [
      'failed',
      { last_outcome: 'failed' as const },
      "Prossima lettura: oggi 16:15. L'ultima non è riuscita.",
      false,
    ],
  ])('says %s', async (_, state, text, off) => {
    const shown = await show(state);
    expect(shown.text).toBe(text);
    expect(shown.button?.textContent.trim()).toBe('Leggi ora');
    expect(shown.off).toBe(off);
    shown.button!.click();
    expect(store.start).toHaveBeenCalledTimes(off ? 0 : 1);
  });

  it('turns the button on by itself when the hour has passed', async () => {
    const { fixture } = await show({ can_start_at: '2026-12-31T13:00:10Z' });
    store.now.set(new Date('2026-12-31T13:00:15Z'));
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('[aria-disabled]')).toBeNull();
  });

  it('has no button with the collection off', async () => {
    const shown = await show({ enabled: false, next_at: null, can_start_at: null });
    expect(shown.text).toBe('La lettura automatica è spenta.');
    expect(shown.button).toBeNull();
  });

  it('is not there until something is known', async () => {
    const shown = await show(null);
    expect(shown.text).toBe('');
    expect(shown.button).toBeNull();
  });

  it('says that the reading did not start', async () => {
    store.notStarted.set(true);
    expect((await show({})).text).toContain('La lettura non è partita: riprova più tardi.');
  });
});
