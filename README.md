# meteo-vda

Keeps the measurements of the Valle d'Aosta weather stations and answers, through
an API, "what are the conditions here?". First client: the planned routes of
[Zonedose](https://github.com/paologiachino/zonedose). Second: its own website, in
`frontend/`, which the service serves beside the API. It has a map of the
stations, a page with the charts of each one, a comparison of the snow, the webcams, and the natural
events found in the measurements.

**Status**: the service can read the source and keep an archive, but **the
collection is off** unless it is switched on (below). The API
answers from the archive.

- Design: [docs/superpowers/specs/2026-12-24-weather-api-design.md](docs/superpowers/specs/2026-12-24-weather-api-design.md)
- Website: [design](docs/superpowers/specs/2026-12-25-weather-website-design.md), [plan](docs/superpowers/plans/2026-12-25-weather-website.md)
- Plans: [skeleton and probe](docs/superpowers/plans/2026-12-24-weather-skeleton-and-probe.md), [archive and API](docs/superpowers/plans/2026-12-24-weather-archive-and-api.md)

## Development

Only Docker is needed. The service uses port 8090 and the database 5433, so they
can run beside Zonedose.

Once, then replace every `CHANGE_ME`:

```sh
cp .env.example .env
```

The database, the migrate step and the service:

```sh
docker compose up -d web
```

```sh
curl http://localhost:8090/api/v1/health
```

Tests and style check:

```sh
docker compose run --rm tests
```

The website, with the service running (Node.js from `frontend/.nvmrc`). `/api` is
forwarded to it:

```sh
cd frontend
```

```sh
npm ci
```

```sh
npm start
```

It opens on http://localhost:4200. Its checks:

```sh
npm run lint && npm run format:check && npm test -- --watch=false && npm run build
```

The production image and its smoke test, from the root:

```sh
docker build -t meteo-vda:dev .
```

```sh
set -a; . ./.env; set +a; SMOKE_DB_HOST=db scripts/smoke-test-image.sh meteo-vda:dev meteo-vda-dev_default meteo-vda-dev-db-1
```

## How it runs

One image, with the website's files in `wwwroot`, and two commands: `migrate` applies the numbered SQL files of
`src/MeteoVda.Web/Data/Migrations` and exits; without a command it is the service.

| Variable | Used by | Role |
|---|---|---|
| `METEO_VDA_DB_MIGRATION_CONNECTION` | `migrate` | owns the tables |
| `METEO_VDA_DB_CONNECTION` | the service | reads and writes rows only |
| `METEO_VDA_COLLECT` | the service | `true` to read the source; anything else, or nothing, is no |

With the collection on, the first run asks for the list, and the details and a
year of values of every station: about 190 requests in 25 minutes. Then every 4 hours
the last 48 hours of each station: about 560 requests a day. A person can have it start
sooner, with "Leggi ora" in the page "Dati", once an hour at most: 2200 requests a day at
worst. A restart does not ask
again, but waits for its turn. A run that stops goes on from where it was, and
a week off leaves no hole. The outcomes are in the table `collector_runs`.

After a run that ended well, the service also asks for the two years before the first one, to
know what is normal at each station: a year of a station at a time, 50 in a run at most, about
190 in all, once. It stops for good if the first three stations give nothing so old. The
columns `history_*` of `stations` say how far it is; to try again, put them back to `NULL`,
`NULL` and 0.

After each collection the service looks for natural events in the whole archive and
replaces those it had found. With the collection off, it does so only at the start, if it
never did or the rules in the code have changed. The rules are in
`src/MeteoVda.Web/Events`. The thresholds are changed in the page "Soglie"
(`/soglie`, from "Dati"), which finds the events again and keeps every version; the
initial ones, in `EventThresholds.cs`, are estimates, not official ones. [Design](docs/superpowers/specs/2026-12-30-weather-events-design.md),
[plan](docs/superpowers/plans/2026-12-30-weather-events.md).

The page of an event has a map of the region in 17 zones ([design](docs/superpowers/specs/2026-12-31-event-page-design.md)).
`scripts/draw-event-zones.py` draws them, only when the zones change, from the ISTAT boundaries of
the municipalities (CC BY 4.0, by openpolis/geojson-italy) and the Mapzen Terrain Tiles (EU-DEM, Copernicus).

The webcams are a list kept by hand in `src/MeteoVda.Web/Webcams/WebcamList.cs`
([design](docs/superpowers/specs/2027-01-01-webcams-design.md)): one that is added, moved or removed is
corrected there. The service neither asks their sources nor keeps the photos, which the browser
loads from [LoveVda](https://www.lovevda.it/it/prima-di-partire/webcam),
[Panoramica](https://live.panoramica.it/valledaosta/) and [Panomax](https://explore.panomax.com/en).
Before the service can be reached from the internet, ask the owners for permission.

The map of the stations has five styles, as in Zonedose ([design](docs/superpowers/specs/2027-01-01-map-styles-design.md)):
OpenStreetMap, OpenTopoMap and three of Maptoolkit, whose Community License asks for an open-source project
and for its logo and credit always in sight. The browser loads them from their providers. A button makes the
map as large as the window, with the filters and the list over it ([design](docs/superpowers/specs/2027-01-01-full-map-design.md)).

## API

Under `/api/v1`, read-only but for the reading of the stations and the thresholds of the events, described in `/api/v1/openapi.json`; a request for each
endpoint is in `bruno/`. At most 600 requests a minute in all.

| Endpoint | Gives |
|---|---|
| `GET /stations` | the active stations, with the last measurement of each parameter |
| `GET /stations/latest` | for every active station: the last values, the precipitation of 24 hours, the change in snow depth over 24 and 72 |
| `GET /stations/{id}/series?parameter=&from=&to=&step=hour\|day` | what a station measured, 366 days at most |
| `POST /stations/{id}/read` | reads a station from the source now: once an hour each, 10 an hour in all; `503` with the collection off |
| `GET /collection` | when all the stations are read next, from when a person can have them read, how the last time went |
| `POST /collection` | reads all the stations from the source now, in some minutes: once an hour in all; `503` with the collection off |
| `POST /conditions` | the conditions near at most 50 points: now, and over the last 24 and 72 hours |
| `GET /archive` | what the archive holds: since when, how many stations and measurements, by type of value and year, and the space it takes |
| `GET /webcams` | the webcams of the region: where they are, and the photo or the iframe of their source |
| `GET /events?from=&to=&type=` | the natural events that touch a period, 366 days at most: snowfalls, intense or prolonged rain, heat for the season, foehn |
| `GET /events/thresholds` | from when on something is an event: the values in use, the initial ones, their limits, the latest 100 changes |
| `PUT /events/thresholds` | saves all the thresholds and finds the events again, both or neither: how many of each type in the last year, before and after |
| `GET /health` | whether the service works, and when the source was last read |

What was not measured is absent, or `null`, never 0.

There is no login. The `PUT` only takes values within limits, and it and `POST /collection` only
JSON, which another website open in the same browser cannot send. Before the service can be reached from the internet, it
needs a login.

`conditions` takes the points in the body, `{ "points": [{ "lat": 45.7, "lon": 6.9,
"elevation": 2000 }] }`, and neither stores nor logs them. Each value comes from the
nearest station within 15 km and 500 m of height that has it, with its instant (a
period: its first and last hour measured), the station with its position, and how far it is. The rules are in `src/MeteoVda.Web/Conditions/ConditionsRules.cs`.

## The source

[Regione Autonoma Valle d'Aosta, Centro Funzionale](https://presidi2.regione.vda.it/str_dataview),
licence CC BY 4.0. The data are published without validation.

## Licence

[AGPL-3.0](LICENSE). It does not cover what comes from others: the recorded answers of the source
(`tests/MeteoVda.Tests/Recorded`) and the boundaries of the zones, both CC BY 4.0, and Maptoolkit's logo
([credits](frontend/public/images/CREDITS.md)).
