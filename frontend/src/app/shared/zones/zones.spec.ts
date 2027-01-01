import { zoneAt, zoneOf, zoneOutline, ZONES } from './zones';

const at = (
  municipality: string | null,
  elevation: number | null,
  latitude: number | null = 45.7,
  longitude: number | null = 7.3,
) => zoneOf({ municipality, elevation, latitude, longitude })?.name ?? null;

describe('zoneOf', () => {
  it('has 17 zones, each with its own address', () => {
    expect(ZONES.length).toBe(17);
    expect(new Set(ZONES.map(({ address }) => address)).size).toBe(17);
    expect(ZONES.map(({ address }) => address)).toContain('rhemes-e-valsavarenche');
  });

  it('is the valley floor below its elevation, and the slope from there up', () => {
    expect(at('Quart', 550)).toBe('Fondovalle Aosta');
    expect(at('Quart', 900)).toBe('Saint-Barthélemy');
    expect(at('Courmayeur', 1224)).toBe('Fondovalle Valdigne');
    expect(at('Courmayeur', 3300)).toBe('Valdigne');
    expect(at('Verrès', 390)).toBe('Bassa valle');
    // Below that elevation, but not in the main valley
    expect(at('Gressoney-Saint-Jean', 500)).toBe('Valle del Lys');
  });

  it('is decided by the position where a municipality is on both sides of the valley', () => {
    expect(at('Avise', 1900, 45.74, 7.12)).toBe('Saint-Nicolas e Sarre');
    expect(at('Avise', 1900, 45.68, 7.12)).toBe('Valgrisenche');
    // Without one, the first that has it
    expect(at('Avise', 1900, null, null)).toBe('Valgrisenche');
  });

  it('knows a municipality however it is written', () => {
    expect(at('SAINT RHEMY EN BOSSES', 2000)).toBe('Gran San Bernardo');
    expect(at('Étroubles', 1300)).toBe('Gran San Bernardo');
  });

  it('is nothing when the municipality is not known', () => {
    expect(at(null, 1000)).toBeNull();
    expect(at('Ivrea', 250)).toBeNull();
  });

  it('is not the valley floor when the elevation is not known', () => {
    expect(at('Quart', null)).toBe('Saint-Barthélemy');
  });
});

describe('zoneAt', () => {
  it('is the zone drawn there', () => {
    expect(zoneAt(45.608, 7.355)?.name).toBe('Cogne');
    expect(zoneAt(45.7378, 7.3195)?.name).toBe('Fondovalle Aosta');
    expect(zoneAt(45.07, 7.68)).toBeNull();
  });
});

describe('zoneOutline', () => {
  it('is closed, and inside the region', () => {
    for (const zone of ZONES) {
      const outline = zoneOutline(zone);
      expect(outline.at(-1)).toEqual(outline[0]);
      for (const [longitude, latitude] of outline) {
        expect(longitude).toBeGreaterThanOrEqual(6.79);
        expect(longitude).toBeLessThan(7.95);
        expect(latitude).toBeGreaterThan(45.46);
        expect(latitude).toBeLessThanOrEqual(45.99);
      }
    }
  });
});
