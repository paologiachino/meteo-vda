# meteo-vda: the webcams, design

Status: approved by the owner on 2027-01-01. It follows the
[website's design](2026-12-25-weather-website-design.md) and the webcam rules of the
[first design](2026-11-22-meteo-vda-design.md), section 5 bis.

"My call" marks a choice the owner was told and did not change.

## Intent

See the webcams of Valle d'Aosta as pins on the map, beside the stations, and in a section of
their own with the list. My reading of the why: to check snow and sky by eye before going out.

## Goals

- A pin with a camera for each webcam, not to be taken for the value of a station.
- A page "Webcam" in the menu, with the list.
- Each photo with its source and the link to the original page.

## Non-goals

- Downloading, keeping or analysing the photos: the browser loads them from the source.
- Reading the sources' pages on a schedule.
- The webcam nearest to a station in the station's page.

## Anti-goals (a failure even if it works)

- A photo passed off as live: on 2027-01-01 at 13:00 the one of Rhêmes was of 10:30.
- A pin in the wrong place.
- A webcam taking the room of a measurement on the map.

## The sources (read on 2027-01-01)

| Source | Webcams | Photo | Position |
|---|---|---|---|
| [LoveVda](https://www.lovevda.it/it/prima-di-partire/webcam) | 28 | `https://www.lovevda.it/Media/LovevdaResp/Cache/Webcam/big_<code>.jpg`, 1280x960; all have place and time written on them, 20 the elevation too | on its [map](https://www.lovevda.it/it/prima-di-partire/webcam/webcam-map) |
| [Panoramica](https://live.panoramica.it/valledaosta/) | 11, of which 3 in maintenance | its address changes with every shot; the site offers an iframe, `<page>?share=1` | in its page |
| [Panomax](https://explore.panomax.com/en) | 16, all with images of the day | a 360° panorama, in the iframe that the site offers: the page of the webcam | on its map |
| [Rhêmes Turismo](https://www.rhemesturismo.it/webcam/) | its 360° one is of Panomax | not read: the site closed the connection | of Chanavey, given by the owner |

- LoveVda's photos are sent with `Cache-Control: max-age=604800`: without a changing address the
  browser could show one a week old. Each is asked for with the current ten minutes in the address.
- LoveVda's firewall refused an automated browser, while a plain request naming another
  site as its referrer got the photo. The owner saw the photos in an ordinary browser.

## Positions and elevations

The positions are the sources', but for five that the owner gave on 2027-01-01, as the sources' were
wrong or doubtful: Ollomont and Courmayeur - Punta Helbronner (LoveVda), Torgnon, Torgnon - Croix de
Djeun and Torgnon - Plan Prorion (Panoramica). A webcam without a sure position stays in the list,
without a pin.

The elevation is the one written on LoveVda's photos, read once on the same day with the owner's yes:
20 of 28 have it. Panoramica does not say it. Panomax writes it in the name of 11 of its 16.

The 16 of Panomax are those of its map inside the region: the two of Ceresole Reale are beyond the
border. **Fun Park**, named in the notes of 2026-11-22, is not added: its position is ten metres from
LoveVda's "Rhêmes-Notre-Dame", and the owner does not see it on the page of the source any more.

## Approaches

| Approach | For | Against |
|---|---|---|
| **1. A file in the repository, checked by hand, given by the API** (chosen) | Every correction is reviewed and has its history; other clients can use it; no new table | A webcam added or moved by the source must be corrected by hand |
| 2. A table of the database | Could be changed without a release | A migration for every correction, for 55 rows that hardly change |
| 3. Reading the sources' pages on a schedule | Always up to date, maintenance included | Breaks when a page changes; more requests to sites that did not ask for them |

## API

`GET /api/v1/webcams`: `{ "webcams": [...] }`, each with `id` (text), `name`, `source` (name),
`page_url`, `image_url` or `embed_url` (the other `null`), `latitude`, `longitude`, `elevation_m`.
What is not known is `null`. With a Bruno request, as every endpoint. It makes no request and reads no table.

## Map

- The pins are shown when the page opens: the owner's choice. A button "Webcam" hides them, and
  the address remembers it, as the other choices.
- A value of a station comes first where there is no room: the pin becomes a dot.
- The search acts on the webcams too. The filter by elevation keeps only those whose elevation is known.
- The webcams do not depend on the quantity chosen, and are not in the list beside the map,
  which is of measurements (changed the same day by the [zones](2027-01-01-map-zones-design.md)).
- A pin opens a popover: name, photo, source, link to the original page.
- If the webcams cannot be read, the map of the stations works all the same.

## Page "Webcam" (`/webcam`)

- All the webcams by name, with photo, source, link to the original page, search by name, and
  "Vedi sulla mappa" for those with a position, which opens the map on that webcam.
- LoveVda's photos load as they come into view; the iframes of Panoramica and Panomax, heavy, only when they are opened.
- It says that the photos are not live and that their time is the one written on them.
- A photo that does not load says so, and the link to the page stays.
- **"Schermo intero"**, asked by the owner the same day: a button on every webcam, here and in the popover
  of the map, opens it as large as the window, over the page. Esc or × closes it. Once something is pressed
  inside an iframe, Esc goes to its site and not to ours: × is left.

## Permission

No explicit licence to reuse LoveVda's photos was found. Before the website can be reached from the
internet, the owners (Region, Panoramica, Panomax and the owners of their webcams) must be asked, as
the first design already says. Panoramica and Panomax offer the iframe for other sites.

## Testing

Backend: every webcam has source, page and one of photo or iframe, unique ids, a position inside
the region or none, and the endpoint works without the database's tables. Frontend with made-up
answers, never the sources: pins on and hidden, search, elevation, popover, list, iframe only on
request, photo that fails. MapLibre stays behind its fake.
