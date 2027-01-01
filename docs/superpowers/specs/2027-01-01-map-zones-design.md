# meteo-vda: the zones on the map page, design

Status: approved by the owner on 2027-01-01. It follows the [webcams' design](2027-01-01-webcams-design.md)
and the zones of the [page of an event](2026-12-31-event-page-design.md).

"My call" marks a choice the owner was told and did not change.

## Intent

Look at one valley at a time, its measurements and its webcams together (my reading of the why).

## What a person sees

- **A button "Stazioni"** hides the stations from the map and the list, as "Webcam" does with its
  pins. Choosing a quantity shows them again (my call).
- **Two views of the map**, "Cartina", as today and at first, and "Zone": the 17 zones of the events,
  with all the pins on them and no street map under them: the owner's choice. The zones have one
  neutral colour, because the values are on the pins (my call). Zoom and drag stay.
- **A zone pressed** has a coral edge, and the list has only its stations and its webcams, those
  that are not hidden. Pressed again, or with "Tutta la Valle", the list has all of them. A menu with
  the names does the same, for who does not use a mouse. The pins of the other zones stay.
- **A pin pressed** opens its popover, as today, and does not change the zone.
- **The list** has the stations and, after them, the webcams, in both views. A webcam pressed in the list
  opens its pin on the map.
- View, zone and what is hidden are in the address: `vista=zone`, `zona=`, `stazioni=no`, `webcam=no`.

## The zone of each

- A station: the rule of the events, by municipality and elevation. So the two pages agree; near a
  border its pin can be just beyond it.
- A webcam: the drawing that has its position, as its municipality is not known. All of them are in one.

## Approaches

| Approach | For | Against |
|---|---|---|
| **1. The same map, with the zones as a layer in place of the street map** (chosen) | Pins, zoom and popovers work as they are | The zones cannot be reached with the keyboard: hence the menu |
| 2. The same, over the street map | Streets and villages to find one's way | Crowded with the pins |
| 3. The drawing of the page of an event | Already there, and reached with the keyboard | Pins and popovers to be made again, without zoom |

## Testing

Zones from a position; address; buttons; list by zone, with each of the two hidden; pressing a zone with
a popover open. MapLibre stays behind its fake: the layer is checked in a real browser.
