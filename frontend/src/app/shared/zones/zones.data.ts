// Written by scripts/draw-event-zones.py: to change the zones, change that.
// Boundaries: ISTAT, CC BY 4.0, by openpolis/geojson-italy. Elevations: Mapzen Terrain Tiles,
// produced using Copernicus data and information funded by the European Union - EU-DEM layers.

/** Of the drawing; the longitude and the latitude become a point of it. */
export const DRAWING = { west: 6.8, north: 45.988, scaleX: 561.404, scaleY: 804.256 };

export interface ZoneData {
  name: string;
  municipalities: readonly string[];
  /** Of the valley floor: only the stations below, in metres. */
  below: number | null;
  /** x,y of each corner, as the points of a polygon. */
  corners: string;
  /** Where its number is written. */
  middle: readonly [number, number];
}

export const ZONE_DATA: readonly ZoneData[] = [
  {
    name: 'Valdigne',
    municipalities: ['Courmayeur', 'La Thuile', 'Pré-Saint-Didier', 'Morgex', 'La Salle'],
    below: null,
    corners:
      '111,287 121,288 126,281 123,264 142,242 161,239 170,228 125,197 122,191 109,189 99,197 92,190 96,184 85,162 86,136 96,139 103,149 104,163 115,172 142,174 163,187 171,203 176,201 172,171 176,153 168,136 156,124 169,104 165,90 156,79 138,53 125,57 115,71 115,80 108,96 87,102 80,112 55,117 45,111 36,124 24,117 14,120 3,138 6,153 1,166 4,194 10,200 6,208 14,224 26,239 52,251 58,248 65,270 74,274 90,268 110,279',
    middle: [52, 203],
  },
  {
    name: 'Valgrisenche',
    municipalities: ['Valgrisenche', 'Arvier', 'Avise'],
    below: null,
    corners:
      '137,394 138,381 149,353 158,345 160,331 173,313 172,288 182,272 181,267 195,259 194,246 207,239 198,240 190,233 177,228 170,228 161,239 142,242 123,264 126,281 121,288 111,287 104,293 100,321 109,331 106,342 110,356 107,368 115,379 112,388 123,394',
    middle: [134, 314],
  },
  {
    name: 'Rhêmes e Valsavarenche',
    municipalities: [
      'Rhêmes-Notre-Dame',
      'Rhêmes-Saint-Georges',
      'Introd',
      'Valsavarenche',
      'Villeneuve',
    ],
    below: null,
    corners:
      '264,381 263,368 271,343 257,315 249,314 240,292 231,254 232,246 215,247 207,239 194,246 195,259 181,267 182,272 172,288 173,313 160,331 158,345 149,353 138,381 137,394 143,397 139,415 150,413 171,419 177,411 181,387 189,379 193,410 201,403 224,408 237,416 251,397 260,394',
    middle: [211, 339],
  },
  {
    name: 'Cogne',
    municipalities: ['Cogne', 'Aymavilles'],
    below: null,
    corners:
      '396,327 388,306 376,288 362,282 345,261 327,259 323,264 297,272 270,260 261,233 238,251 232,246 231,254 240,292 249,314 257,315 271,343 263,368 264,381 293,381 314,372 324,379 343,364 348,355 364,348 373,332 387,326',
    middle: [315, 318],
  },
  {
    name: 'Saint-Nicolas e Sarre',
    municipalities: ['Avise', 'Saint-Nicolas', 'Saint-Pierre', 'Sarre', 'Aosta'],
    below: null,
    corners:
      '176,153 172,171 176,201 171,203 185,220 225,221 230,213 247,211 269,196 281,191 281,181 259,173 246,177 237,170 210,170 201,158 189,150',
    middle: [201, 194],
  },
  {
    name: 'Gran San Bernardo',
    municipalities: [
      'Saint-Rhémy-en-Bosses',
      'Saint-Oyen',
      'Etroubles',
      'Allein',
      'Gignod',
      'Doues',
    ],
    below: null,
    corners:
      '169,104 156,124 168,136 176,153 189,150 201,158 210,170 237,170 246,177 259,173 281,181 289,176 281,152 289,142 292,127 271,105 258,103 256,86 251,77 236,79 225,91 219,104 198,87 179,103',
    middle: [240, 134],
  },
  {
    name: 'Valpelline',
    municipalities: ['Valpelline', 'Ollomont', 'Oyace', 'Bionaz', 'Roisan'],
    below: null,
    corners:
      '251,77 256,86 258,103 271,105 292,127 289,142 281,152 289,176 302,178 312,154 321,157 337,149 346,138 364,135 377,114 387,112 389,94 410,89 423,83 425,64 441,56 442,41 449,33 455,15 443,14 437,2 421,1 417,8 419,20 415,26 394,22 377,34 379,42 360,47 355,56 339,62 327,73 306,59 294,62 279,53 258,79',
    middle: [324, 110],
  },
  {
    name: 'Envers di Aosta',
    municipalities: [
      'Jovençan',
      'Gressan',
      'Charvensod',
      'Pollein',
      'Brissogne',
      'Saint-Marcel',
      'Fénis',
      'Chambave',
    ],
    below: null,
    corners:
      '388,306 415,287 419,266 412,222 404,214 396,219 381,214 364,219 334,216 284,225 261,233 270,260 297,272 323,264 327,259 345,261 362,282 376,288',
    middle: [381, 251],
  },
  {
    name: 'Saint-Barthélemy',
    municipalities: ['Saint-Christophe', 'Quart', 'Nus', 'Saint-Denis', 'Verrayes', 'Chambave'],
    below: null,
    corners:
      '410,89 389,94 387,112 377,114 364,135 346,138 337,149 321,157 312,154 302,178 364,188 370,182 399,182 439,187 445,180 432,163 423,160 412,145 419,130 407,98',
    middle: [385, 154],
  },
  {
    name: 'Valtournenche',
    municipalities: ['Valtournenche', 'Torgnon', 'Antey-Saint-André', 'Chamois', 'La Magdeleine'],
    below: null,
    corners:
      '455,15 449,33 442,41 441,56 425,64 423,83 410,89 407,98 419,130 412,145 423,160 432,163 445,180 449,172 461,181 477,179 485,162 480,137 485,126 497,112 492,104 499,92 495,84 492,61 497,56 508,62 524,52 510,44 511,32 495,25 482,9 471,14',
    middle: [451, 108],
  },
  {
    name: 'Champorcher',
    municipalities: [
      'Champorcher',
      'Pontboset',
      'Champdepraz',
      'Issogne',
      'Hône',
      'Bard',
      'Pontey',
      'Donnas',
      'Châtillon',
      'Montjovet',
      'Arnad',
    ],
    below: null,
    corners:
      '555,330 537,323 524,311 513,308 516,295 500,279 487,274 483,259 475,248 478,238 479,220 474,210 461,208 440,210 405,212 404,214 412,222 419,266 415,287 388,306 396,327 411,330 417,324 431,319 452,333 454,342 468,336 492,351 499,346 518,346 524,352 537,341',
    middle: [453, 289],
  },
  {
    name: "Val d'Ayas",
    municipalities: [
      'Ayas',
      'Brusson',
      'Challand-Saint-Anselme',
      'Challand-Saint-Victor',
      'Verrès',
      'Emarèse',
      'Saint-Vincent',
      'Châtillon',
      'Montjovet',
      'Arnad',
    ],
    below: null,
    corners:
      '524,52 508,62 497,56 492,61 495,84 499,92 492,104 497,112 485,126 480,137 485,162 477,179 490,189 499,205 503,231 501,245 510,246 509,261 531,278 536,296 556,303 552,295 552,256 555,239 563,235 575,206 564,192 558,178 557,161 551,151 555,135 552,123 552,83 560,56 544,41 532,39',
    middle: [522, 172],
  },
  {
    name: 'Valle del Lys',
    municipalities: [
      'Gressoney-La-Trinité',
      'Gressoney-Saint-Jean',
      'Gaby',
      'Issime',
      'Fontainemore',
      'Lillianes',
      'Perloz',
      'Pont-Saint-Martin',
    ],
    below: null,
    corners:
      '560,56 552,83 552,123 555,135 551,151 557,161 558,178 564,192 575,206 563,235 555,239 552,256 552,295 556,303 565,305 570,318 589,310 605,312 615,320 616,303 626,285 638,283 640,277 624,255 620,243 638,212 634,197 618,192 597,159 596,135 603,130 597,119 603,107 597,76 597,58 572,50',
    middle: [590, 272],
  },
  {
    name: 'Fondovalle Valdigne',
    municipalities: ['Courmayeur', 'Pré-Saint-Didier', 'Morgex', 'La Salle'],
    below: 1300,
    corners:
      '177,228 185,220 171,203 163,187 142,174 115,172 104,163 103,149 96,139 86,136 85,162 96,184 92,190 99,197 109,189 122,191 125,197 170,228',
    middle: [151, 197],
  },
  {
    name: 'Fondovalle Aosta',
    municipalities: [
      'Avise',
      'Arvier',
      'Villeneuve',
      'Introd',
      'Aymavilles',
      'Saint-Pierre',
      'Sarre',
      'Jovençan',
      'Gressan',
      'Aosta',
      'Charvensod',
      'Pollein',
      'Saint-Christophe',
      'Quart',
      'Brissogne',
      'Saint-Marcel',
      'Nus',
      'Fénis',
    ],
    below: 900,
    corners:
      '207,239 215,247 232,246 238,251 261,233 284,225 334,216 364,219 381,214 396,219 404,214 405,212 406,197 399,182 370,182 364,188 302,178 289,176 281,181 281,191 269,196 247,211 230,213 225,221 185,220 177,228 190,233 198,240',
    middle: [301, 200],
  },
  {
    name: 'Fondovalle Châtillon',
    municipalities: [
      'Verrayes',
      'Saint-Denis',
      'Chambave',
      'Pontey',
      'Châtillon',
      'Saint-Vincent',
      'Montjovet',
    ],
    below: 800,
    corners:
      '478,238 489,246 501,245 503,231 499,205 490,189 477,179 461,181 449,172 445,180 439,187 399,182 406,197 405,212 440,210 461,208 474,210 479,220',
    middle: [473, 194],
  },
  {
    name: 'Bassa valle',
    municipalities: [
      'Champdepraz',
      'Verrès',
      'Issogne',
      'Arnad',
      'Hône',
      'Bard',
      'Donnas',
      'Pont-Saint-Martin',
    ],
    below: 600,
    corners:
      '570,318 565,305 556,303 536,296 531,278 509,261 510,246 501,245 489,246 478,238 475,248 483,259 487,274 500,279 516,295 513,308 524,311 537,323 555,330',
    middle: [496, 258],
  },
];
