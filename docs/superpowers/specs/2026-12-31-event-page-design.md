# The page of an event, with the map of the zones — design

Status: approved by the owner on 2026-12-31.

"My call" marks a choice the owner has not made.

## Why

The owner wants to see where in the region an event was and how strong, on a stylised map, and
to look at the stations of a zone and at each elevation. A row that opens in the list has no
room for it.

## What a person sees

- **The list** stays short: each event is a link to its page, and nothing opens in the list any more.
- **The page:** sign, title, when, how strong. Then the map and, beside it (below, on a phone),
  the values by elevation and the stations. At first of the whole region.
- **A zone pressed** on the map has a coral edge, and the values and the stations are only its own.
  "Tutta la Valle" goes back. A menu with the names does the same: the valley floor is thin on a phone.
- **An elevation pressed** leaves only its stations, within the zone, and the map follows: each
  zone has the value and the colour of its stations at that elevation, on the same scale, and a
  zone without any is blank and cannot be chosen. A menu above the map does the same, because on
  a phone the table is below it. A zone chosen keeps the elevation.
- Of a snowfall, each station has the new snow and, under it, all that is on the ground then.
- Zone and elevation are in the address: a link shows the same.

## The map

- 17 zones, from the municipality and the elevation of a station. The valley floor is below
  1300 m in Valdigne, 900 at Aosta, 800 at Châtillon, 600 in the Bassa valle.
- Colour and number: the highest value of the zone. One hue for each type, darker where it was
  stronger, with fixed steps (my call), so that two events can be compared.
- A municipality can be on both sides of the main valley: above the floor, the zone is the one
  whose drawing has the station's position.
- Two kinds without a colour: out of the event; no station that measured then, hatched.
- The shapes are made once from the ISTAT boundaries and an elevation model, simplified, and kept
  in the repository with the script, `scripts/draw-event-zones.py`, which writes them
  for the website and for the service, where the rule of the foehn counts them. The page tells the source. Nothing is asked to other sites.

## The address

An event has no number of its own: each calculation replaces them all. The address has the type,
the beginning and the first station, and the page asks the events from a day before to a day
after, with the API as it is. If a calculation moves the beginning a little, it is still found. If
it is gone: "Questo evento non c'è più", with the link to the list.

## Limits

- The stations out of the event have their name and "fuori dall'evento" or "nessuna misura", not
  their value: that would need more questions for each page. It can come later. Not "sotto la
  soglia", as in the draft: one can pass the threshold and be out, alone or far from the others.
- "Nessuna misura" is known from the last measurement of a station: one that began after an old
  event is shown as out of it.
- A new spelling of a municipality at the source could leave a station without a zone: the page
  says how many are.
- Heat: the colour is the difference from the normal, and the highest temperature is under it. By
  the temperature alone the valley floor would always be the darkest.

## Approaches

1. **A page for each event** (chosen): room for the map, an address to share, the list quick.
2. The map inside the row that opens: no new page, but cramped, and a phone would scroll a lot.
3. A panel beside the list: fine on a wide screen only.
