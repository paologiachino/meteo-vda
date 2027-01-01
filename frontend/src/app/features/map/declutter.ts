/** A station has the number of its source, a webcam a name. */
export type MarkerId = number | string;

/** A marker on the screen, in pixels: where its centre is and how wide its value is. */
export interface Placed {
  id: MarkerId;
  x: number;
  y: number;
  width: number;
}

const HEIGHT = 24;
const GAP = 2;

/**
 * Which markers have room for their value, the first ones first: the others are
 * dots until the map is closer, or the values would cover each other.
 */
export function withRoom(markers: readonly Placed[]): Set<MarkerId> {
  const shown: Placed[] = [];
  for (const marker of markers) {
    const free = shown.every(
      (other) =>
        Math.abs(marker.x - other.x) >= (marker.width + other.width) / 2 + GAP ||
        Math.abs(marker.y - other.y) >= HEIGHT + GAP,
    );
    if (free) {
      shown.push(marker);
    }
  }
  return new Set(shown.map((marker) => marker.id));
}
