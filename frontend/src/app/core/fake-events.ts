import { EventAmount, EventStation, NaturalEvent } from './meteo-api.types';

/** For the tests: made-up events, of one station when nothing else is given. */
export function event(given: Partial<NaturalEvent> = {}): NaturalEvent {
  return {
    type: 'snowfall',
    start: '2026-12-23T21:00:00+00:00',
    end: '2026-12-24T01:00:00+00:00',
    ongoing: false,
    confirmed: true,
    elevation_band: null,
    with_foehn: false,
    stations: [eventStation(1)],
    ...given,
  };
}

export function eventStation(
  id: number,
  amounts: Partial<Record<EventAmount['name'], number>> = {},
  given: Partial<EventStation> = {},
): EventStation {
  return {
    id,
    name: `Stazione ${id}`,
    elevation_m: null,
    start: '2026-12-23T21:00:00+00:00',
    end: '2026-12-24T01:00:00+00:00',
    may_be_snow: false,
    amounts: Object.entries(amounts).map(([name, value]) => ({
      name: name as EventAmount['name'],
      unit: '',
      value,
      at: '2026-12-24T01:00:00+00:00',
    })),
    ...given,
  };
}
