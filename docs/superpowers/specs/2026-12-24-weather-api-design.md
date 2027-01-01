# Weather service: stations, archive and API — design

Date: 2026-12-24 · Status: approved by the owner on 2026-12-24

Replaces the technology, architecture and first scope of the
[design of 2026-11-22](2026-11-22-meteo-vda-design.md) and its Python plan. What
that document says about the source, snow rules, webcams and MCP stays valid as
the starting point for the later steps.

"My call" marks a choice the owner has not made: approving this document
confirms it.

## Intent

Keep the measurements of the Valle d'Aosta weather stations and answer, through
an API, "what are the conditions here?". First client: Zonedose, for the points
of a route planned on Komoot. Later: a website of its own, and other clients.

Decided by the owner on 2026-12-24:

- only the station measurements, no forecasts;
- a repository of its own, with the same technologies as Zonedose;
- the website comes later, but backend and frontend are made to work through the
  API.

## Goals

- An archive of hourly measurements: the last 365 days, then kept up to date.
- An API to list stations, read a series, and read the conditions near points.
- Every client uses the same public API, the future website included.

## Non-goals of this first version

- The website. Then, each with its own design: snow quality report, MCP server
  for Claude, webcams.
- Forecasts and avalanche risk.
- Values estimated for a point (my call): the API gives the measurements of the
  nearby stations with their distance and height difference. The estimate of the
  earlier design comes with the snow report, which needs it.
- User accounts and personal data.

## Anti-goals (a failure even if it works)

- Overloading the region's site.
- A measurement shown without its time, its station, or how far the station is.
- An old value passed off as current.
- The points of a person's route kept or written in the logs.

## The source

`https://presidi2.regione.vda.it/str_dataview`: about 100 stations, a value
every 10 minutes, published without validation. Licence CC BY 4.0, stated on its
[download page](https://presidi2.regione.vda.it/str_dataview_download) (read on
2026-12-24): reuse is free with attribution.

There is no documented API: the site's own pages read the data from internal
endpoints that need a session token. So:

- **First step, a probe**: for one station, record the shape of the answers, the
  longest interval accepted, the time step, and whether 365 days are available.
  It needs the owner's explicit yes, as the earlier design asked.
- The owner writes to the Centro Funzionale to tell them about the use and ask
  whether an access is foreseen. An official one would replace the collector's
  client only.
- One request at a time, with a pause between them; after a refusal, one retry
  with a new session, then stop until the next run.

## Approaches

| Approach | For | Against |
|---|---|---|
| **1. ASP.NET Core service, without Orchard** (recommended) | Same language, database access, tests and frontend as Zonedose; small and quick to start | The site will have no ready-made admin for articles |
| 2. A second Orchard Core platform | Exactly the same stack; editorial content ready | Users, tenants, recipes and upgrades to maintain for a service with no users and no content |
| 3. The Python service already planned | Plan already written | Not the technologies the owner asked for |

## Architecture

One repository: `src/` (.NET 10), `tests/`, `bruno/`, later `frontend/`
(Angular, Tailwind CSS). One container with two parts:

- **Collector**: a background task that reads the source and saves. The station
  list once a week, new values every 4 hours (60 minutes at first) for the last 48 hours, so
  corrections are picked up; the first load goes in blocks and can resume.
- **API**: reads the archive only. It never calls the source, so it answers also
  when the source is down.

A separate one-off migrate step creates the tables with the migrator role; the
service runs with a role that only reads and writes rows, as in Zonedose.

**Database** (my call): a database of its own in PostgreSQL. It needs no
PostGIS: with 100 stations the nearest are found by simple arithmetic.

- `stations`: id, name, network, municipality, elevation, coordinates, active.
- `measurements`: station, parameter, instant (UTC), value; one row for each.
- `collector_runs`: start, end, outcome, without tokens.

Parameters of the first version: temperature, precipitation, snow depth, wind
speed and direction, humidity.

## API

JSON, under `/api/v1`, described by an OpenAPI document, each
endpoint with a Bruno request:

- `GET /stations`: with coordinates, elevation, parameters, last measurement.
- `GET /stations/{id}/series?parameter=&from=&to=&step=hour|day`: at most 366
  days.
- `POST /conditions`: `{ points: [{ lat, lon, elevation }] }`, at most 50. For
  each point and parameter, the nearest suitable station with a recent value:
  value, instant, station (with its position, to draw it on a map), distance,
  height difference; and for the last 24 and
  72 hours, minimum and maximum temperature, total precipitation, change in snow
  depth.
- `POST /stations/{id}/read`, added when the collection went to every 4 hours:
  reads one station from the source now. The only one that is not read-only, so
  with strict limits: a station once an hour (the measurements are hourly), 10 an
  hour in all, nothing for half an hour after a refusal, and nothing while the
  collection runs or where it is off.
- `GET /health`: also says when the source was last read.

Rules:

- **Points in the body**, never in the address, which ends up in access logs.
  They are not stored nor logged.
- **Suitable station** (my call, starting values in one place in the code):
  within 15 km and 500 m of height difference. Beyond that the answer is "no
  data", never the value of a far station. Outside Valle d'Aosta it is always
  "no data", unless a station is that near.
- **Recent**: measured in the last 6 hours, since the source is read every 4 (my call).
- Every answer names the source and its licence, and says the data are not
  validated.
- **Access** (my call, instead of the bearer token of the earlier design): no
  login, on a private network, with a limit on requests. The data are public, and a
  website cannot keep a token secret. The day it is reachable from outside, this
  is decided again.

Zonedose calls it from its own backend, with the address in a `ZONEDOSE_*`
variable. If the service does not answer, the route page works without the
conditions. That part gets its design in the Zonedose repository.

## Testing

- The source's client on recorded answers with no token in them, never on the
  real site: renewal of the session, refusal, pause between requests.
- Archive: a value corrected later, a gap, a resumed first load, two runs at
  once.
- Conditions: no station near, a station without the parameter, a stopped
  station, the limits of distance and height, change of day and of legal time.
- API: limits, wrong input, points absent from the logs.

## Delivery

Small pull requests to `main`:

1. Skeleton: solution, CI, container, migrate step, `GET /health`.
2. The probe and notes on the source, with recorded answers.
3. Client of the source and station list.
4. Archive, first load and updates.
5. `stations` and `series`.
6. `conditions`.
7. Deployment.

Then the conditions on the route page, in Zonedose; then the website.

## After the probe

Added on 2026-12-24 from the [notes on the source](../../source-notes.md);
approving the [plan](../plans/2026-12-24-weather-archive-and-api.md) confirms it.
All are my calls.

- **No blocks**: a year of a station comes in one request.
- **The collector is off by default** (`METEO_VDA_COLLECT`): switching it on is a
  decision of the owner, not of a deploy.
- **A station that measured less than half of a period is not suitable for it**:
  some do not measure precipitation in winter, and their silence is not 0 mm.
- **The change in snow depth compares two medians of 6 hours**: single values
  jump by 20 cm and more without new snow.
- **A point without elevation is accepted**: a GPX can have none. Only the
  distance is checked then, and the answer says the height difference is unknown.
- **A daily series has no wind direction**: its mean would mean nothing.
- **Values impossible in nature count as missing**; nothing else is corrected.

## Left to the builder

- Size of the load blocks, table details, layout of the solution, name of the
  internal address.
