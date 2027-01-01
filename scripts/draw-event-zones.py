#!/usr/bin/env python3
"""Draws the zones of the maps, for the website and for the service:
frontend/src/app/shared/zones/zones.data.ts and src/MeteoVda.Web/Events/ZoneData.cs.

To run again only when the zones change. It asks nothing of the region's site:

    pip install contourpy numpy pillow shapely
    python3 scripts/draw-event-zones.py
    cd frontend && npx prettier --write src/app/shared/zones/zones.data.ts

Boundaries of the municipalities: ISTAT, CC BY 4.0, by github.com/openpolis/geojson-italy.
Elevations: Mapzen Terrain Tiles; Europe terrain data produced using Copernicus data and
information funded by the European Union - EU-DEM layers.
"""

import io
import json
import math
import urllib.request
from pathlib import Path

import contourpy
import numpy as np
import shapely
from PIL import Image
from shapely.geometry import Polygon, shape

ROOT = Path(__file__).parent.parent
OUT = ROOT / "frontend/src/app/shared/zones/zones.data.ts"
OUT_SERVICE = ROOT / "src/MeteoVda.Web/Events/ZoneData.cs"
# Pinned: the same boundaries each time
MUNICIPALITIES = "https://raw.githubusercontent.com/openpolis/geojson-italy/{}/geojson/limits_R_2_municipalities.geojson"
REVISION = "ba3347df3a53352891109f8198c597a0273684c0"
TERRAIN = "https://s3.amazonaws.com/elevation-tiles-prod/terrarium/11/{}/{}.png"

# The slopes and the side valleys, from west to east. A municipality on both sides of the main
# valley is in two: there the position of a station decides.
SLOPES = {
    "Valdigne": ["Courmayeur", "La Thuile", "Pré-Saint-Didier", "Morgex", "La Salle"],
    "Valgrisenche": ["Valgrisenche", "Arvier", "Avise"],
    "Rhêmes e Valsavarenche": ["Rhêmes-Notre-Dame", "Rhêmes-Saint-Georges", "Introd", "Valsavarenche", "Villeneuve"],
    "Cogne": ["Cogne", "Aymavilles"],
    "Saint-Nicolas e Sarre": ["Avise", "Saint-Nicolas", "Saint-Pierre", "Sarre", "Aosta"],
    "Gran San Bernardo": ["Saint-Rhémy-en-Bosses", "Saint-Oyen", "Etroubles", "Allein", "Gignod", "Doues"],
    "Valpelline": ["Valpelline", "Ollomont", "Oyace", "Bionaz", "Roisan"],
    "Envers di Aosta": ["Jovençan", "Gressan", "Charvensod", "Pollein", "Brissogne", "Saint-Marcel", "Fénis", "Chambave"],
    "Saint-Barthélemy": ["Saint-Christophe", "Quart", "Nus", "Saint-Denis", "Verrayes", "Chambave"],
    "Valtournenche": ["Valtournenche", "Torgnon", "Antey-Saint-André", "Chamois", "La Magdeleine"],
    "Champorcher": ["Champorcher", "Pontboset", "Champdepraz", "Issogne", "Hône", "Bard", "Pontey", "Donnas",
                    "Châtillon", "Montjovet", "Arnad"],
    "Val d'Ayas": ["Ayas", "Brusson", "Challand-Saint-Anselme", "Challand-Saint-Victor", "Verrès", "Emarèse",
                   "Saint-Vincent", "Châtillon", "Montjovet", "Arnad"],
    "Valle del Lys": ["Gressoney-La-Trinité", "Gressoney-Saint-Jean", "Gaby", "Issime", "Fontainemore", "Lillianes",
                      "Perloz", "Pont-Saint-Martin"],
}
# The main valley, below an elevation that goes down with it.
FLOORS = {
    "Fondovalle Valdigne": (1300, ["Courmayeur", "Pré-Saint-Didier", "Morgex", "La Salle"]),
    "Fondovalle Aosta": (900, ["Avise", "Arvier", "Villeneuve", "Introd", "Aymavilles", "Saint-Pierre", "Sarre", "Jovençan",
                               "Gressan", "Aosta", "Charvensod", "Pollein", "Saint-Christophe", "Quart", "Brissogne",
                               "Saint-Marcel", "Nus", "Fénis"]),
    "Fondovalle Châtillon": (800, ["Verrayes", "Saint-Denis", "Chambave", "Pontey", "Châtillon", "Saint-Vincent", "Montjovet"]),
    "Bassa valle": (600, ["Champdepraz", "Verrès", "Issogne", "Arnad", "Hône", "Bard", "Donnas", "Pont-Saint-Martin"]),
}

# The drawing is 640 wide; on so small a region, degrees are straight enough
WEST, NORTH, WIDTH = 6.80, 45.988, 640
SCALE_Y = WIDTH / ((7.94 - WEST) * math.cos(math.radians(45.73)))
SCALE_X = SCALE_Y * math.cos(math.radians(45.73))


def drawn(geometry):
    return shapely.transform(geometry, lambda p: np.column_stack([(p[:, 0] - WEST) * SCALE_X, (NORTH - p[:, 1]) * SCALE_Y]))


def pieces(geometry):
    return [p for p in getattr(geometry, "geoms", [geometry]) if p.geom_type == "Polygon"]


def largest(geometry):
    return max(pieces(geometry), key=lambda p: p.area)


def get(address):
    with urllib.request.urlopen(address, timeout=60) as answer:
        return answer.read()


def municipalities():
    features = json.loads(get(MUNICIPALITIES.format(REVISION)))["features"]
    return {f["properties"]["name"]: drawn(shape(f["geometry"])).buffer(0) for f in features}


def terrain():
    """Longitudes, latitudes and elevations, a point each 160 metres or so."""
    xs, ys, side = range(1062, 1070), range(728, 734), 2**11 * 256

    def tile(x, y):
        rgb = np.asarray(Image.open(io.BytesIO(get(TERRAIN.format(x, y)))).convert("RGB")).astype(float)
        return rgb[..., 0] * 256 + rgb[..., 1] + rgb[..., 2] / 256 - 32768

    heights = np.vstack([np.hstack([tile(x, y) for x in xs]) for y in ys])[::3, ::3]
    column = np.arange(heights.shape[1]) * 3 + 0.5 + xs[0] * 256
    row = np.arange(heights.shape[0]) * 3 + 0.5 + ys[0] * 256
    return column / side * 360 - 180, np.degrees(np.arctan(np.sinh(np.pi * (1 - 2 * row / side)))), heights


def below(ground, height):
    """Without the hills in the middle, which are of the valley too."""
    points, offsets = contourpy.contour_generator(*ground, fill_type="OuterOffset").filled(-100, height)
    return drawn(shapely.union_all([Polygon(p[o[0] : o[1]]).buffer(0) for p, o in zip(points, offsets)]))


def touching(piece, zones):
    """The zone with the longest side in common."""
    return max(zones, key=lambda name: zones[name].buffer(0.2).intersection(piece.buffer(0.2)).area)


def draw(towns):
    region, ground = shapely.union_all(list(towns.values())), terrain()
    zones, taken = {}, Polygon()
    for name, (height, names) in FLOORS.items():
        valley = below(ground, height).intersection(shapely.union_all([towns[n] for n in names]))
        # A little wider than it is, or it could not be seen on a phone
        valley = largest(largest(valley.buffer(-1.2).buffer(5.5)).buffer(3).buffer(-3).intersection(region).difference(taken))
        zones[name] = Polygon(valley.exterior)
        taken = taken.union(zones[name])

    floors, homes = dict(zones), {}
    for name, names in SLOPES.items():
        for town in names:
            homes.setdefault(town, []).append(name)
    parts = {name: [] for name in SLOPES}
    undecided = []
    for town, names in homes.items():
        for piece in pieces(towns[town].difference(taken)):
            (parts[names[0]] if len(names) == 1 else undecided).append(piece)
    slopes = {name: largest(shapely.union_all(p).buffer(0.05)) for name, p in parts.items()}
    # What the valley cut off, and the municipalities on both its sides: to the neighbour
    undecided += [p for name, part in parts.items() for p in pieces(shapely.union_all(part)) if not slopes[name].covers(p)]
    for piece in sorted(undecided, key=lambda p: -p.area):
        name = touching(piece, slopes)
        slopes[name] = shapely.union_all([slopes[name], piece.buffer(0.05)])

    cover, taken = {}, Polygon()
    for name, zone in {**floors, **slopes}.items():
        cover[name] = largest(zone.difference(taken))
        taken = taken.union(cover[name])
    names = [*SLOPES, *FLOORS]
    # The same corners on both sides of a border, or they would come apart
    clean = shapely.coverage_clean([cover[n] for n in names], snapping_distance=0.5, gap_width=1)
    return dict(zip(names, shapely.coverage_simplify(list(clean), 5.5)))


def text(value):
    return json.dumps(value, ensure_ascii=False)


def main():
    towns = municipalities()
    assert {t for names in SLOPES.values() for t in names} == set(towns)
    lines = [
        "// Written by scripts/draw-event-zones.py: to change the zones, change that.",
        "// Boundaries: ISTAT, CC BY 4.0, by openpolis/geojson-italy. Elevations: Mapzen Terrain Tiles,",
        "// produced using Copernicus data and information funded by the European Union - EU-DEM layers.",
        "",
        "/** Of the drawing; the longitude and the latitude become a point of it. */",
        f"export const DRAWING = {{ west: {WEST}, north: {NORTH}, scaleX: {SCALE_X:.3f}, scaleY: {SCALE_Y:.3f} }};",
        "",
        "export interface ZoneData {",
        "  name: string;",
        "  municipalities: readonly string[];",
        "  /** Of the valley floor: only the stations below, in metres. */",
        "  below: number | null;",
        "  /** x,y of each corner, as the points of a polygon. */",
        "  corners: string;",
        "  /** Where its number is written. */",
        "  middle: readonly [number, number];",
        "}",
        "",
        "export const ZONE_DATA: readonly ZoneData[] = [",
    ]
    service = [
        *lines[:3],
        "",
        "namespace MeteoVda.Web.Events;",
        "",
        "/// <param name=\"Below\">Of the valley floor: only the stations below, in metres.</param>",
        "/// <param name=\"Corners\">x,y of each corner, as the points of a polygon.</param>",
        "public sealed record ZoneDrawn(string Name, IReadOnlyList<string> Municipalities, int? Below, string Corners);",
        "",
        "/// <summary>The zones of the maps, as the website has them. The longitude and the latitude become a point of the drawing.</summary>",
        "public static class ZoneData",
        "{",
        f"    public const double West = {WEST};",
        f"    public const double North = {NORTH};",
        f"    public const double ScaleX = {SCALE_X:.3f};",
        f"    public const double ScaleY = {SCALE_Y:.3f};",
        "",
        "    public static IReadOnlyList<ZoneDrawn> All { get; } =",
        "    [",
    ]
    for name, zone in draw(towns).items():
        below_m, names = FLOORS.get(name, (None, SLOPES.get(name)))
        corners = " ".join(f"{x:.0f},{y:.0f}" for x, y in largest(zone).exterior.coords[:-1])
        middle = [round(v) for v in shapely.maximum_inscribed_circle(largest(zone)).coords[0]]
        lines.append(f"  {{ name: {text(name)}, municipalities: {text(names)}, below: {text(below_m)}, "
                     f"corners: {text(corners)}, middle: {text(middle)} }},")
        service.append(f"        new({text(name)}, {text(names)}, {text(below_m)}, {text(corners)}),")
    OUT.write_text("\n".join([*lines, "];", ""]), encoding="utf-8")
    OUT_SERVICE.write_text("\n".join([*service, "    ];", "}", ""]), encoding="utf-8")


if __name__ == "__main__":
    main()
