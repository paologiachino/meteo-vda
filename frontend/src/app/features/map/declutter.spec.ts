import { withRoom } from './declutter';

const at = (id: number | string, x: number, y: number, width = 30) => ({ id, x, y, width });

describe('withRoom', () => {
  it('gives the room to the first of those that overlap', () => {
    expect([...withRoom([at(1, 0, 0), at(2, 20, 10), at(3, 40, 0)])]).toEqual([1, 3]);
    expect([...withRoom([at(2, 20, 10), at(1, 0, 0), at(3, 40, 0)])]).toEqual([2]);
  });

  it('keeps those that are above each other, or side by side', () => {
    expect(withRoom([at(1, 0, 0), at(2, 0, 26), at(3, 32, 0)]).size).toBe(3);
  });

  it('counts the width of both', () => {
    expect(withRoom([at(1, 0, 0, 60), at(2, 40, 0, 30)]).size).toBe(1);
  });

  it('leaves to a webcam the room that the stations before it do not take', () => {
    const stations = [at(1, 0, 0), at(2, 100, 0)];
    expect([...withRoom([...stations, at('a', 20, 0), at('b', 50, 0)])]).toEqual([1, 2, 'b']);
  });

  it('shows one of two in the same place', () => {
    expect([...withRoom([at(1, 5, 5), at(2, 5, 5)])]).toEqual([1]);
  });
});
