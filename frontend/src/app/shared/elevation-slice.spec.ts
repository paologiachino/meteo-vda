import { elevationSlices, isInSlice, sliceName } from './elevation-slice';

describe('elevation slices', () => {
  it.each([
    [499.9, 0],
    [500, 500],
    [1999.9, 1500],
    [2000, 2000],
  ])('has %d m in the slice from %d m, and in all of them', (elevation, from) => {
    expect([0, 500, 1000, 1500, 2000].filter((slice) => isInSlice(elevation, slice))).toEqual([
      from,
    ]);
    expect(isInSlice(elevation, null)).toBe(true);
  });

  it('has a station without an elevation only in all of them', () => {
    expect(isInSlice(null, null)).toBe(true);
    expect(isInSlice(null, 0)).toBe(false);
  });

  it('has a name for each', () => {
    expect(sliceName(0)).toBe('Sotto 500\u00a0m');
    expect(sliceName(1500)).toBe('1500-2000\u00a0m');
  });

  it('offers those with something, the highest first', () => {
    expect(elevationSlices([1690, null, 341, 2541, 1951])).toEqual([
      { from: 2500, elevation: '2500-3000\u00a0m' },
      { from: 1500, elevation: '1500-2000\u00a0m' },
      { from: 0, elevation: 'Sotto 500\u00a0m' },
    ]);
  });
});
