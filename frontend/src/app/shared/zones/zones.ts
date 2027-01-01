import { Station } from '../../core/stations.store';
import { DRAWING, ZONE_DATA, ZoneData } from './zones.data';

/** A part of the region: a side valley, a slope, or a piece of the valley floor. */
export interface Zone extends ZoneData {
  /** As the address writes it. */
  address: string;
}

export const ZONES: readonly Zone[] = ZONE_DATA.map((data) => ({
  ...data,
  address: plain(data.name).replaceAll(' ', '-'),
}));

/** By municipality, as it can be written in different ways. */
const HOMES = new Map<string, Zone[]>();
for (const zone of ZONES) {
  for (const municipality of zone.municipalities) {
    const key = plain(municipality);
    HOMES.set(key, [...(HOMES.get(key) ?? []), zone]);
  }
}

/** Null when the municipality is not known, or is not of the region. */
export function zoneOf({
  municipality,
  elevation,
  latitude,
  longitude,
}: Pick<Station, 'municipality' | 'elevation' | 'latitude' | 'longitude'>): Zone | null {
  const homes = HOMES.get(plain(municipality ?? '')) ?? [];
  const floor = homes.find(
    ({ below }) => below !== null && elevation !== null && elevation < below,
  );
  if (floor) {
    return floor;
  }
  // More than one: the municipality is on both sides of the main valley
  const slopes = homes.filter(({ below }) => below === null);
  return (
    slopes.find(
      (zone) => latitude !== null && longitude !== null && has(zone, latitude, longitude),
    ) ??
    slopes[0] ??
    null
  );
}

/** The one drawn there, whatever the elevation: for what has no municipality. Null out of the region. */
export function zoneAt(latitude: number, longitude: number): Zone | null {
  return ZONES.find((zone) => has(zone, latitude, longitude)) ?? null;
}

/** Its border on a map: longitude and latitude of each corner, the first one again at the end. */
export function zoneOutline({ corners }: Zone): [number, number][] {
  const points = cornersOf(corners).map(([x, y]): [number, number] => [
    DRAWING.west + x / DRAWING.scaleX,
    DRAWING.north - y / DRAWING.scaleY,
  ]);
  return [...points, points[0]];
}

function cornersOf(corners: string): number[][] {
  return corners.split(' ').map((corner) => corner.split(',').map(Number));
}

/** Lower case, without accents, and a space for all that is not a letter. */
function plain(name: string): string {
  return name
    .normalize('NFD')
    .replace(/\p{M}/gu, '')
    .toLowerCase()
    .replace(/[^a-z]+/g, ' ')
    .trim();
}

/** Whether the point is inside: a line from it crosses the border an odd number of times. */
function has({ corners }: Zone, latitude: number, longitude: number): boolean {
  const x = (longitude - DRAWING.west) * DRAWING.scaleX;
  const y = (DRAWING.north - latitude) * DRAWING.scaleY;
  const points = cornersOf(corners);
  return points.reduce((inside, [x1, y1], i) => {
    const [x2, y2] = points[(i + 1) % points.length];
    const crosses = y1 > y !== y2 > y && x < x1 + ((y - y1) * (x2 - x1)) / (y2 - y1);
    return crosses ? !inside : inside;
  }, false);
}
