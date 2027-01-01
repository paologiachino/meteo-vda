# meteo-vda: the website, design

Status: approved by the owner on 2026-12-25, with the look of the pages; built
the same day. It follows the
[API's design](2026-12-24-weather-api-design.md).

## Intent

A website to look at the measurements of the Valle d'Aosta stations: which
temperature, snow, rain and wind there are now, and how they changed. My reading of
the why, which the owner accepted: to decide a day out and to follow the snow.

## Goals

- See at a glance where it is cold, windy, wet or snowy, on a map.
- Follow one station over a day, a week, a month and a year.
- Compare the snow of all the stations that measure it.
- Work on a phone (375 px, no horizontal scroll) as on a desktop.

## Non-goals of this version

- Forecasts and avalanche risk; webcams; a judgement on the quality of the snow;
  the MCP server for Claude. The last three may come later, each with its design.
- Accounts, preferences kept on the server, access from the internet.

## Anti-goals (a failure even if it works)

- A value without its time, or an old one that looks current.
- A sensor's error shown as new snow.
- Opening a page that makes the service ask the region's site.

## Constraints

- Data from the public API only, `/api/v1`, like any other client.
- The source is read every 4 hours: this is not a live site, and it says so.
- Licence CC BY 4.0, data without validation: the source is named on every page.
- On a private network, no login, as the API today.

## Approaches

| Approach | For | Against |
|---|---|---|
| **1. Angular in `frontend/` of this repository** (chosen) | Foreseen by the API's design; same technologies, map and charts as Zonedose; released with its API | A second frontend to keep up to date |
| 2. A section of Zonedose | Nothing new to deploy | Public data mixed with personal data, behind a login that is not needed |
| 3. A new Orchard tenant | Ready for articles | Users and an admin panel for a site with no content to edit |

## Pages

Italian only. Menu: Mappa, Neve. Every page ends with the source, its licence, "dati
non validati" and when the source was last read.

### Map (`/`)

- All the active stations with a position. One quantity at a time, chosen above
  the map: temperature (at first), snow depth, precipitation of the last 24 hours,
  wind. The value is written on the marker; colour helps but never says it alone.
- A value older than 6 hours is grey, with its time. A station that does not measure
  the chosen quantity is not on the map; the list says how many are left out.
- Beside the map, below it on a phone, the list: search by name or municipality,
  filter by elevation (all, or slices of 500 m as in the events), order by value.
  Search and filter act on the map too.
- A marker opens a popover with all the station's last values and the link to its page.
- Quantity and filters are in the address, so that a link gives the same view.

### Station (`/stazioni/:id`)

- Name, municipality, elevation; the last value of each quantity it measures, with
  its time.
- "Aggiorna" reads the station now (`POST /stations/{id}/read`), with the limits
  already there; a refusal is explained in plain words. Never by itself.
- Period: 24 hours, 7 days (at first), 30 days, a year. By hour up to 30 days, by
  day for the year, with minimum and maximum. One chart for each quantity, on the
  same time axis; quantities the station does not measure are absent.
- Missing hours are a gap in the line, never a straight line or a 0.

### Snow (`/neve`)

- The stations with a recent snow depth, in order of depth (at first), or of
  change over 24 or 72 hours; filter by elevation as on the map.
- Change is between medians of 6 hours, as in `ConditionsRules`, not between two
  values. Without enough hours it is "n.d.".
- A station whose sensor jumped in the last 72 hours is marked "salto sospetto", with the
  size of the jump; what a jump is, is in the
  [design of the events](2026-12-30-weather-events-design.md#snowfall). By change, the
  marked ones come after the others: a jump is not new snow. On
  2026-12-25, when each step over 10 cm was a jump, it marked 6 stations of 34, one with
  a jump of 283 cm: in a year such steps are 178 of 146,618.

## What the API needs

`GET /stations` says when each quantity was last measured, but not its value, and
nothing gives all the stations at once. A new endpoint:

`GET /stations/latest`: for each active station its id and, for each quantity
measured in the last 24 hours, `{ name, unit, value, at }`; the total of
precipitation over 24 hours with the hours measured; the change in snow depth over
24 and 72 hours; the largest step of the snow in one hour over 72 hours, and its
largest suspicious jump. What is missing is `null`, never 0. With a Bruno request, as every endpoint. The client
joins it with `GET /stations` by id.

The limit of 120 requests a minute for everybody is low: a station page asks for up
to 5 series, and Zonedose shares it. It becomes 600; the pages' files do not count.

## Architecture

- `frontend/`: Angular, TypeScript, Tailwind CSS, MapLibre with OpenStreetMap's
  tiles, ECharts, Vitest: the versions of Zonedose. The map and chart wrappers are
  copied from there; a shared package is not worth it for two sites.
- **One container, as today** (my call): the Dockerfile builds the frontend and
  ASP.NET Core serves it from `wwwroot`, with every address that is neither a file
  nor under `/api` answered by `index.html`. No other server and no new
  address. Files with a hash in the name are cached for good, `index.html` never.
- An unknown address under `/api` stays a 404 in JSON, not the page.
- In development `npm start` forwards `/api` to port 8090.
- A deployment with its own copy of the Dockerfile needs the same change,
  **after** `frontend/` is on `main`, or its build would not find the folder. Until
  then the image has no pages: the API works as before and `/` is a 404.

## Look

Zonedose's palette and type ("Notte e corallo"), so that the two sites look related,
with its own name, "Meteo VdA". Wind in km/h, as in Zonedose; times of Europe/Rome.

## Errors

- The API does not answer: a message and "Riprova", with the page's frame in place.
- No recent collection (over 6 hours): a notice at the top with the time of the last.
- OpenStreetMap's tiles missing: markers and list still work.

## Testing

Backend on a real PostgreSQL: a stale station, one with no snow, missing hours, a
jump, a change without enough hours, precipitation never measured. Frontend with
Vitest and made-up answers: old values, gaps, refusals of "Aggiorna", filters in the
address. Never the region's site. In CI: lint, format, tests, build, and the smoke
test of the image asks for the page as well as for the API.

## Delivery

Small pull requests to `main`:

1. `GET /stations/latest` and the request limit.
2. The Angular skeleton, served by the container, with CI; then the deployment.
3. Map and list.
4. Station page.
5. Snow page.

After 2 the site is online and grows with each step.
