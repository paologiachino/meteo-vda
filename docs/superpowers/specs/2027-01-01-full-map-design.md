# meteo-vda: the map as large as the window, design

Status: approved by the owner on 2027-01-01. The large map is the one of
[Zonedose](https://github.com/paologiachino/zonedose), with the filters at the top and, since the owner
asked for it on the same day, the list at the left.

"My call" marks a choice the owner was told and did not change.

## Intent

Look at the region on a large map without losing the values and the filters (my reading of the why).

## What a person sees

- **A button under the one of the styles**, the same as in Zonedose, makes the map as large as the
  window, under the menu of the site. The same button and the X of the list go back to the normal
  page; "Back" too, when it was opened from there.
- **The filters in a box at the top**, all of them: quantity, stations and webcams, street map or
  zones, zone, search, elevation.
- **The stations and the webcams in a box at the left**, the list of today with its counts.
- Both boxes close from their title, to leave the map free, as in Zonedose.
- The buttons of the map stay at its right, where no box covers them.
- A marker opens the popover of today, in the part of the map that no box covers.
- Filters, point and zoom stay when it opens and closes: what was in the middle of the map is then in the
  middle of the part that no box covers.
- **On a phone** the list is a panel under the map, down at first as in Zonedose; the filters are at
  the top, closed in one row (my call).
- The page opens with the large map, since the owner asked for it on the same day; at first it
  opened with the normal one. The address of the normal page has `schermo=ridotto`.
- The normal page changes only for the button.

The source of the data, which is in the footer of the other pages, is at the end of the list: the large
map has no footer. Nothing covers the credits of the map and the logo that some styles want.

## Approaches

| Approach | For | Against |
|---|---|---|
| **The same page, laid out otherwise** (chosen) | One map, one set of filters, one list | The template has two layouts |
| A page of its own | The normal page is not touched | Filters and list twice |
| The full screen of the browser | No layout to write | Hides the menu of the site, unlike Zonedose; not on every phone |

## Not in it

The charts, the sections and the 3D view of the large map of Zonedose. The maps of the other pages.
