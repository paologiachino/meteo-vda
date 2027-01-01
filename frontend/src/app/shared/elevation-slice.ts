/** Metres in each slice of elevation. */
export const SLICE_M = 500;

export interface ElevationSlice {
  /** Where the slice begins, in metres. */
  from: number;
  /** "1500-2000 m". */
  elevation: string;
}

/** Where the slice of an elevation begins. */
export function sliceOf(elevation: number): number {
  return Math.floor(elevation / SLICE_M) * SLICE_M;
}

/** If an elevation is in a slice. All are when it is null, also those not known. */
export function isInSlice(elevation: number | null, slice: number | null): boolean {
  return slice === null || (elevation !== null && sliceOf(elevation) === slice);
}

export function sliceName(from: number): string {
  return `${from > 0 ? `${from}-` : 'Sotto '}${from + SLICE_M}\u00a0m`;
}

/** The slices with at least one of the elevations, the highest first. */
export function elevationSlices(elevations: readonly (number | null)[]): ElevationSlice[] {
  const found = new Set(elevations.filter((of) => of !== null).map(sliceOf));
  return [...found].sort((a, b) => b - a).map((from) => ({ from, elevation: sliceName(from) }));
}
