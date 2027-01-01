# Weather website — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a website shows the measurements of the stations: a map, a page for each station, the snow of all of them.

**Architecture:** An Angular application in `frontend/`, built into the image of the service and served by it. It reads the public API only, with one new endpoint for the last values of all the stations.

**Tech Stack:** ASP.NET Core on .NET 10; Angular 22 (standalone, zoneless, signals), Tailwind CSS 4, MapLibre, ECharts, Vitest, at the versions of Zonedose's `frontend/package.json`.

**Spec:** `docs/superpowers/specs/2026-12-25-weather-website-design.md`

**Scope:** one pull request to `main` for each task; the deployment is updated after Task 2.

## Global Constraints

- Everything of the `CLAUDE.md` holds: small tested steps, no secret, tables unchanged, times in UTC in the API.
- Tests never call the region's site nor OpenStreetMap. No page calls `POST /stations/{id}/read` by itself.
- Interface in Italian; code, comments and documents in English. Times of Europe/Rome, decimal comma, wind in km/h (the API gives m/s).
- A missing value is absent or "n.d.", never 0. A value older than 6 hours is grey, with its time.
- Every page: "Fonte: Regione Autonoma Valle d'Aosta, Centro Funzionale, CC BY 4.0. Dati non validati." and the time of the last reading.
- No horizontal scroll at 375 px; everything works with the keyboard; colour is never the only sign.
- Code copied from Zonedose comes with its tests, cut to what is used here.

## Review Focus

1. A station whose snow sensor jumped and came back: marked, and its change not passed off as new snow (Tasks 1 and 5).
2. The collection stopped for a day: nothing looks current, and the notice says since when (Tasks 1 and 3).
3. A station without position, without elevation or that never measured anything: listed or left out without breaking the map or the order (Task 3).
4. A link opened directly on `/stazioni/1600`, or a wrong id: the page, or "stazione non trovata", never a blank page or JSON (Tasks 2 and 4).
5. Period changed quickly, or the page left, while series are loading: an older answer never replaces a newer one (Task 4).

---

### Task 1: `GET /stations/latest`

Branch `feature/stations-latest`.

**Files:**
- Create: `src/MeteoVda.Web/Conditions/{MeasuredHours.cs,LatestConditions.cs}`, `bruno/stations/latest.yml`
- Modify: `src/MeteoVda.Web/Conditions/{NearbyConditions.cs,ConditionsRules.cs}`, `src/MeteoVda.Web/Data/ArchiveQueries.cs`, `src/MeteoVda.Web/Api/StationsEndpoints.cs`, `src/MeteoVda.Web/Service.cs`, `README.md`, the Bruno notes that name the limit
- Test: `tests/MeteoVda.Tests/{LatestTests.cs,StationsTests.cs}`

**Interfaces:**
- Produces, for the frontend:

```json
{ "source": {}, "stations": [ {
  "id": 1600,
  "values": [ { "name": "snow_depth", "unit": "cm", "value": 105.2, "at": "2026-12-25T03:00:00+00:00" } ],
  "precipitation_24_hours": { "total": 3.4, "unit": "mm", "hours": 20 },
  "snow_change_24_hours": -1, "snow_change_72_hours": -19, "snow_largest_step_72_hours": 7
} ] }
```

- `MeasuredHours`: what was private in `NearbyConditions` (last value, share of the period, snow medians), unchanged and used by both; and `LargestStep(hours, now, period) -> double?`, between values exactly one hour apart
- The wind direction is given only when it is of the same hour as the last speed, as in `conditions`
- `ConditionsRules.Shown = 24 h`: older values are not given. `ConditionsRules.RequestsPerMinute` stays in `Service`, now 600
- `ArchiveQueries.MeasuredAsync(after, until, ct)`: every active station, with or without a position; the query of `MeasuredNearAsync` is shared, not copied

- [x] **Step 1: Write the failing tests** in `LatestTests`, clock at 2026-12-24T14:00Z:
  - `Every_active_station_is_there_once`: also one without position and one that measured nothing (`"values":[]`, the rest `null`); not the closed one
  - `The_last_value_comes_with_its_time`: 5 hours old is given with its hour; 25 hours old is absent
  - `A_missing_last_hour_gives_the_one_before`
  - `Precipitation_is_the_total_of_the_hours_measured`: 0.1 ten times and 0 four times give 1, 14 hours; 11 hours measured of 24 give `null`; none, `null` and never 0
  - `Snow_change_is_between_medians`: 6 hours at 50 then, 72 hours later, 6 at 60 with one at 340 give 10; two hours measured of six give `null`
  - `The_largest_step_is_between_consecutive_hours`: 40, 323, 40 gives 283; 40, nothing for a day, 90 gives `null`
  - in `StationsTests`, the limit: refused between 600 and 1200 requests; `latest` names the source and is described in the OpenAPI document
- [x] **Step 2: Run them.** `docker compose run --rm tests`; expected: the new tests fail with 404, the limit's with 120
- [x] **Step 3: Implement**, then the Bruno request with its notes and the README's table
- [x] **Step 4: Run everything.** Same command; expected: all pass, style check clean
- [x] **Step 5: Commit** `feat: last values of all the stations`, pull request. After the deploy: the answer has 93 stations and comes in under a second

### Task 2: The site's skeleton, served by the service

Branch `feature/website-skeleton`.

**Files:**
- Create: `frontend/` (configuration files of Zonedose's, renamed `meteo-vda`; `proxy.conf.json` to port 8090), `frontend/src/{index.html,main.ts,styles.css}`, `frontend/src/app/{app.ts,app.routes.ts,app.config.ts}`, `frontend/src/app/core/{meteo-api.ts,meteo-api.types.ts}`, `frontend/src/app/shared/{format.ts,site-footer.ts,not-found.ts}`, `src/MeteoVda.Web/Pages.cs`
- Modify: `src/MeteoVda.Web/Service.cs`, `Dockerfile`, `.dockerignore`, `.gitignore`, `.github/workflows/ci.yml`, `scripts/smoke-test-image.sh`, `README.md`, `CLAUDE.md`
- Test: `tests/MeteoVda.Tests/PagesTests.cs`, a `*.spec.ts` beside each file

**Interfaces:**
- Produces:
  - `MeteoApi`: `stations()`, `latest()`, `health()`, `hours(id, parameter, from, to)`, `days(...)`, `read(id)`, each an `Observable` of the types in `meteo-api.types.ts`
  - `format.ts`: `formatValue(parameter, value)`, `formatWhen(iso)` ("oggi 4:00", "ieri 23:00", "23 dic 4:00"), `isOld(iso, now)`, `kmh(ms)`
  - routes `/` , `/stazioni/:id`, `/neve`, and "Pagina non trovata"; until their task the pages say "In arrivo"
  - `app.UsePages()`: files from `wwwroot`, `index.html` for the other addresses

- [x] **Step 1: Write the failing tests** of the service, with a `wwwroot` made by the test:
  - `The_page_answers_its_addresses`: `/`, `/neve` and `/stazioni/1600` give `index.html` with `Cache-Control: no-cache`
  - `Hashed_files_are_kept`: `/main-ABCDEFGH.js` has `public, max-age=31536000, immutable`; a missing `.js` is a 404, not the page
  - `The_api_stays_the_api`: `/api/v1/nothing` and `/api/nothing` are 404 and not HTML
  - `Without_pages_the_api_works`: no `wwwroot`, `/` is a 404 and `/api/v1/health` a 200
  - `Pages_are_not_counted_in_the_limit`
- [x] **Step 2: Run them**, expected: they fail; then implement `Pages.cs`
- [x] **Step 3: The frontend**: configuration, then tests and code of `format.ts` (midnight, change of year, summer time, `-0`), `MeteoApi` (addresses and body, with `HttpTestingController`), footer and menu
- [x] **Step 4: Dockerfile and CI**: a `node:26-alpine` stage with `npm ci` and `npm run build`, copied to `wwwroot`; a `Frontend` job as Zonedose's; the smoke test asks `/` and `/neve` for a page whose title is `Meteo VdA`
- [x] **Step 5: Run everything**: `docker compose run --rm tests`; in `frontend/` `npm run lint`, `npm run format:check`, `npm test -- --watch=false`, `npm run build`; the image and its smoke test
- [x] **Step 6: Commit** `feat: skeleton of the website`, pull request
- [x] **Step 7: Deployment**, after the merge, by the owner. Expected: its address shows the site and Zonedose's route page still has its conditions

### Task 3: Map and list

Branch `feature/website-map`.

**Files:**
- Create: `frontend/src/app/features/map/{map-page.ts,map-page.html,station-map.ts,station-list.ts,station-popover.ts,quantity.ts,stations.store.ts,stations.filter.ts}`, `frontend/src/app/shared/{map/maplibre.ts,search.ts,ui/segmented-control.ts,ui/chip-group.ts,stale-notice.ts}`
- Test: a `*.spec.ts` for each

**Interfaces:**
- Produces, for Task 5: `StationsStore` (in `core/`: `stations` joined with `latest` by id, `lastReadAt`, `loading`, `failed`, `load()`), `ElevationBand = 'all' | 'low' | 'middle' | 'high'` (below 1000; 1000 to 2000; above 2000) with `inBand(station, band)`, `StationsStatus` (loading, "Riprova", old readings), `Choice` (one of a row of buttons)
- `quantity.ts`: `Quantity = 'temperature' | 'snow' | 'precipitation' | 'wind'`, for each the value, the text of the marker, the colour step and the order (cold first; most first for the others)
- `StationMapRenderer`, behind a service as Zonedose's, so tests need no WebGL

- [x] **Step 1: Write the failing tests**
  - filter: accents and case ignored, name or municipality; exactly 1000 and 2000 m are in the middle band; without elevation only in `all`
  - quantity: old value grey and with its time; absent, not on the map and counted in "N stazioni non misurano …"; order with equal values by name
  - page: quantity, search and band in the address and back from it, an unknown one ignored; popover from marker and from the keyboard, closed with Esc; a failed answer shows "Riprova", which works; last reading over 6 hours old shows the notice
- [x] **Step 2: Implement**, tests green
- [x] **Step 3: Look at it** in the browser with made-up answers, at 375 px and desktop: markers near each other can all be reached, no horizontal scroll, no errors in the console
- [x] **Step 4: Run the frontend's checks; commit** `feat: map and list of the stations`, pull request

### Task 4: Station page

Branch `feature/website-station`.

**Files:**
- Create: `frontend/src/app/features/station/{station-page.ts,station-page.html,station-series.ts,series-chart.ts,station-refresh.ts,period.ts}`, `frontend/src/app/shared/charts/{chart.ts,chart-renderer.ts,echarts-setup.ts}`
- Test: a `*.spec.ts` for each

**Interfaces:**
- `period.ts`: `Period = '24h' | '7d' | '30d' | '1y'`, `range(period, now) -> { from, to, step }`: hours to 30 days, days for the year; default `7d`, in the address as `?periodo=`
- `series-chart.ts`: pure functions from a series to an ECharts option: line for temperature, humidity and wind, filled line for snow, bars for precipitation, minimum and maximum band by day

- [x] **Step 1: Write the failing tests**
  - a missing hour becomes a gap (`null` in the data), a missing day too; nothing measured in the period: "Nessuna misura in questo periodo", no empty chart
  - only what the station measures is asked and shown; same time axis for all
  - period changed while loading: only the last answer is shown
  - "Aggiorna": `read: true` loads again; `read: false` says "Già aggiornata alle …"; 429 and 503 have their message; nothing is asked on opening
  - unknown station, or an id that is not a number: "Stazione non trovata"
- [x] **Step 2: Implement**, tests green
- [x] **Step 3: Look at it** in the browser, 375 px and desktop, the four periods
- [x] **Step 4: Run the frontend's checks; commit** `feat: page of a station`, pull request

### Task 5: Snow page

Branch `feature/website-snow`.

**Files:**
- Create: `frontend/src/app/features/snow/{snow-page.ts,snow-page.html,snow-order.ts}`
- Modify: `README.md`, `docs/superpowers/specs/2026-12-25-weather-website-design.md` (status)
- Test: `snow-order.spec.ts`, `snow-page.spec.ts`

**Interfaces:**
- Consumes: `StationsStore`, `ElevationBand`, `StaleNotice` (Task 3)
- `SnowOrder = 'depth' | '24h' | '72h'`, in the address as `?ordine=`; `SUSPICIOUS_STEP_CM = 10`, more than that is marked

- [x] **Step 1: Write the failing tests**: orders, with "n.d." always last; a step of 10 not marked, 10.1 marked "salti sospetti, 10 cm"; a depth older than 6 hours left out and counted; 0 cm shown as 0; no station in the band says so
- [x] **Step 2: Implement**, tests green
- [x] **Step 3: Look at it** in the browser, 375 px and desktop
- [x] **Step 4: Run the frontend's checks; commit** `feat: snow of all the stations`, pull request
- [ ] **Step 5: Final review** of the whole site against the spec, with the owner's look at real data
