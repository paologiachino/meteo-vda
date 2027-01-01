import { event, eventStation } from '../../core/fake-events';
import { eventAddress, findEvent, readEventAddress } from './event-address';

const snowfall = event({
  start: '2026-12-28T13:00:00+00:00',
  stations: [eventStation(7), eventStation(8)],
});

describe('the address of an event', () => {
  it('has the type, the beginning and the first station', () => {
    expect(eventAddress(snowfall)).toEqual(['/eventi', 'nevicata', '20261228T1300Z', 7]);
    expect(eventAddress(event({ type: 'prolonged_rain' }))[1]).toBe('pioggia-prolungata');
  });

  it('is read back', () => {
    expect(readEventAddress('nevicata', '20261228T1300Z', '7')).toEqual({
      type: 'snowfall',
      start: new Date('2026-12-28T13:00:00Z'),
      station: 7,
    });
  });

  it.each([
    ['grandine', '20261228T1300Z', '7'],
    ['nevicata', 'ieri', '7'],
    ['nevicata', '20261399T1300Z', '7'],
    ['nevicata', '20261228T1300Z', 'sette'],
  ])('is nothing for %s, %s, %s', (type, start, station) => {
    expect(readEventAddress(type, start, station)).toBeNull();
  });
});

describe('findEvent', () => {
  const asked = readEventAddress('nevicata', '20261228T1300Z', '7')!;

  it('finds it among those of the days around', () => {
    const elsewhere = event({ start: snowfall.start, stations: [eventStation(9)] });
    const rain = event({
      type: 'intense_rain',
      start: snowfall.start,
      stations: [eventStation(7)],
    });
    expect(findEvent([elsewhere, rain, snowfall], asked)).toBe(snowfall);
  });

  it('finds it also when a calculation moved its beginning, or another station is the first', () => {
    const before = event({ start: '2026-12-26T01:00:00Z', stations: [eventStation(7)] });
    const moved = event({
      start: '2026-12-28T10:00:00+00:00',
      stations: [eventStation(8), eventStation(7)],
    });
    expect(findEvent([before, moved], asked)).toBe(moved);
  });

  it('finds nothing when it is not there any more', () => {
    expect(
      findEvent([event({ start: snowfall.start, stations: [eventStation(9)] })], asked),
    ).toBeNull();
  });
});
