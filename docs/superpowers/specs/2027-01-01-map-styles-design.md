# meteo-vda: map styles and a public repository, design

Status: approved by the owner on 2027-01-01. The styles are those of Zonedose
([its design](https://github.com/paologiachino/zonedose/blob/main/docs/superpowers/specs/2026-12-27-map-styles-design.md)).

"My call" marks a choice the owner was told and did not change.

## Intent

Read the measurements together with the relief, the paths or the ski runs (my reading of the why).

## What a person sees

- **A button under the zoom**, the same sheets as in Zonedose, opens a menu: **Standard**
  (OpenStreetMap, as before and still the first one), **Escursioni**, **Bici**, **Inverno**
  (Maptoolkit), **Topografica** (OpenTopoMap). The one in use has a tick.
- Only in the view "Cartina": "Zone" has no map under it (my call).
- The choice is kept in the browser, as in Zonedose, and is not in the address (my call).
- Values, webcams, popovers and zoom are the same on each. The map under them is paler, so that
  the values stand out (my call).
- The logo of Maptoolkit goes with its maps: it is not in "Zone".
- A style that cannot be loaded leaves the map as it is, and says so. Choosing it again tries again.

Not taken from Zonedose: the points of interest, by the owner's choice; the segments, personal data
of Zonedose; the 3D view.

## Approaches

| Approach | For | Against |
|---|---|---|
| Standard and Topografica only | No question of licence | No winter map |
| **All five, with meteo-vda under the AGPL-3.0** (chosen) | The same maps as Zonedose | The repository becomes public |
| All five, private | Nothing to publish | Against Maptoolkit's terms |

## Terms (read on 2027-01-01)

- Maptoolkit, [Community License](https://www.maptoolkit.org/tos): for projects distributed under an
  open-source licence that are not a commercial service, and not for consumers. Its logo (24 px at
  least) and its credit are always visible, and nothing may cover them. No use in printed or exported images.
- OpenTopoMap: CC-BY-SA, with the credit. Volunteers' servers: they ask not to overload them.
- Each provider sees which area is displayed. Nothing is asked of it until its style is chosen.

Until the repository is public under the licence, the three styles of Maptoolkit are not to be released.

## The public repository

- Licence AGPL-3.0, as Zonedose. The data, the zones and Maptoolkit's logo keep their own.
- Nothing on where or how the owner runs the service, in files, commits and pull requests.
- It starts with a history of its own, from the files as they are.
