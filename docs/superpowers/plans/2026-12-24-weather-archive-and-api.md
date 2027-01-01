# Weather service, archive and API — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The service keeps a year of hourly measurements of the stations, up to date, and answers which stations there are, what one measured, and what the conditions are near some points.

**Architecture:** A collector (background task, off by default) reads the source through one polite client and writes the archive. The API reads the archive only. Both are in the one ASP.NET Core application of the skeleton.

**Tech Stack:** as the skeleton, plus AngleSharp (MIT, HTML) and Microsoft.AspNetCore.OpenApi (MIT).

**Spec:** `docs/superpowers/specs/2026-12-24-weather-api-design.md`, with its "After the probe" section. How the source answers: `docs/source-notes.md`.

**Scope:** steps 3 to 6 of the spec's delivery, one pull request to `main` for each task. The deployment (step 7) and the conditions on Zonedose's route page are planned elsewhere.

## Global Constraints

- .NET 10, no Orchard, no PostGIS. Warnings are errors, nullable enabled, versions only in `Directory.Packages.props`, NuGet audit on.
- Settings only from `METEO_VDA_*` environment variables; no secret in the repository.
- The API is under `/api/v1`, read-only, JSON with `snake_case` names, each endpoint with a Bruno request. It never calls the source.
- Requests to the source: one at a time, 5 seconds between the end of one and the start of the next; after a refusal one retry with a new session, then stop until the next run.
- **`METEO_VDA_COLLECT` is off unless it is exactly `true`.** Development and CI never set it: switching it on needs the owner's explicit yes.
- Tests never call the region's site: they use the recorded answers and a fake site on the same machine.
- No session token, cookie or CSRF value in the repository, in the logs or in the database.
- The points a client asks about are neither stored nor logged, at any log level.
- Times in UTC. Every value goes out with its time and its station. A missing value is missing, never 0.
- Every answer with data names the source, its licence (CC BY 4.0) and says the data are not validated.

## Review Focus

1. The service restarted in the middle of the first load, or off for a week: it goes on from where it was and leaves no hole (Task 2).
2. The source answering with an error page, status 200, in the middle of a run: nothing stored is lost or erased, and the run stops (Tasks 1 and 2).
3. A station that does not measure precipitation in winter: "no data" or the next station, never 0 mm (Task 4).
4. Values that are old, because the collector stopped days ago: `conditions` gives none of them as current (Task 4).
5. The day the clocks change, in a daily series: 23 or 25 hours, none counted twice (Task 3).

---

### Task 1: The source's client and the station list

Branch `feature/source-client`.

**Files:**
- Create: `src/MeteoVda.Web/Source/{SourceClient.cs,SourcePages.cs,SourceValues.cs,SourceModels.cs,Parameter.cs}`
- Modify: `Directory.Packages.props` (AngleSharp)
- Test: `tests/MeteoVda.Tests/{SourcePagesTests.cs,SourceValuesTests.cs,SourceClientTests.cs,FakeSource.cs,JumpingClock.cs}`

**Interfaces:**
- Produces:
  - `enum Parameter : short { Temperature = 1, Humidity = 2, SnowDepth = 8, WindSpeed = 10, WindDirection = 11, Precipitation = 93 }`, the numbers of the source; `Name()` gives `temperature`, `humidity`, `snow_depth`, `wind_speed`, `wind_direction`, `precipitation`, and `Unit()` `°C`, `%`, `cm`, `m/s`, `°`, `mm`
  - `record ListedStation(int Id, string Name, string Network)`; `record StationDetails(string? Municipality, double? ElevationMeters, double? Latitude, double? Longitude)`
  - `record Reading(Parameter Parameter, DateTimeOffset At, double? Value)`
  - `SourcePages.Token(string html) -> string?`, `.Stations(string html) -> IReadOnlyList<ListedStation>`, `.Details(string html) -> StationDetails`
  - `SourceValues.Parse(string json) -> IReadOnlyList<Reading>`
  - `SourceClient(Uri baseAddress, TimeProvider time) : IDisposable` with `StationsAsync(ct)`, `DetailsAsync(int id, ct)`, `HourlyAsync(int id, DateTimeOffset from, DateTimeOffset to, ct)`
  - `SourceRefusedException`: the source does not want, or is not able, to answer: stop the run. `SourceFormatException`: this one answer cannot be read: skip the station
  - `FakeSource`: a Kestrel application on a free port that gives the recorded answers, checks token and cookie, records the requests, and can refuse on demand

- [x] **Step 1: Write the failing tests** on the recorded answers:
  - `Stations_are_read`: 5 stations, `1340` is `La Thuile - La Grande Tête`, network `CF`; a page without the table throws `SourceFormatException`
  - `Details_are_read`: station 1000 is `Arvier`, 1238 m, 45.6782, 7.10731; a page without coordinates gives `null`, not 0; coordinates outside 45–47 N, 6–9 E count as missing
  - `Values_are_read`: `values-1340-3-days.json` gives 73 readings for each of 6 parameters, two snow depths `null`; parameters not in `Parameter` are left out; a value that is not a number throws `SourceFormatException`
  - `Impossible_values_are_missing`: temperature outside −60..50, humidity or wind direction outside 0..100 and 0..360, negative precipitation or snow, wind over 100 m/s, snow over 1000 cm: `null`
  - `The_session_is_opened_once`: three questions make one request for the list page and one for each question
  - `Requests_are_five_seconds_apart`: with a clock that jumps to the end of each wait, the second request does not leave before 5 seconds from the end of the first; two callers at once are put one after the other
  - `A_refusal_is_retried_once_with_a_new_session`: a refused token gives a new page, a new token, the answer; refused again, `SourceRefusedException` and no more requests
  - `An_error_page_is_a_refusal`: HTML with status 200, status 500, status 429, a timeout, a body over 10 MB
  - `The_token_is_never_logged_nor_in_the_exceptions`
- [x] **Step 2: Run the tests.** `docker compose run --rm tests`. Expected: they fail.
- [x] **Step 3: Implement.** `SourceClient` owns its `HttpClient`, with a cookie container and no redirects to other hosts, not from `IHttpClientFactory`, whose log can include headers. A `SemaphoreSlim(1)` and the instant the last request ended keep the pause. Timeout 60 s. `User-Agent: weather-station-archive/1.0`. The interval is sent as UTC `yyyy-MM-dd HH:mm:ss`.
- [x] **Step 4: Run the tests and the style check.** Expected: all pass, none skipped.
- [x] **Step 5: Commit** `feat: client of the source and its stations`, open the pull request.

### Task 2: Archive, first load and updates

Branch `feature/archive`.

**Files:**
- Create: `src/MeteoVda.Web/Data/Migrations/0002_archive.sql`, `src/MeteoVda.Web/Data/Archive.cs`, `src/MeteoVda.Web/Collector/{Collection.cs,CollectorService.cs}`
- Modify: `Settings.cs` (`bool Collect`), `Service.cs`, `Api/HealthEndpoint.cs`, `docker-compose.yml` (comment only), `.env.example`, `README.md`
- Test: `tests/MeteoVda.Tests/{ArchiveTests.cs,CollectionTests.cs}`, `HealthTests.cs`

**Interfaces:**
- Consumes: `SourceClient`, `Reading`, `FakeSource`
- Produces:
  - tables:

```sql
CREATE TABLE stations (
    id int PRIMARY KEY,
    name text NOT NULL,
    network text NOT NULL,
    municipality text,
    elevation_m double precision,
    latitude double precision,
    longitude double precision,
    active boolean NOT NULL,
    listed_at timestamptz NOT NULL,   -- the last time it was in the list
    details_read_at timestamptz,
    read_until timestamptz            -- null: never read
);
CREATE TABLE measurements (
    station_id int NOT NULL REFERENCES stations,
    parameter smallint NOT NULL,      -- the source's number, enum Parameter
    measured_at timestamptz NOT NULL,
    value real NOT NULL,              -- a missing value has no row
    PRIMARY KEY (station_id, parameter, measured_at)
);
CREATE TABLE collector_runs (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    started_at timestamptz NOT NULL,
    ended_at timestamptz,
    outcome text CHECK (outcome IN ('done', 'partial', 'refused', 'failed')),
    stations_read int NOT NULL DEFAULT 0
);
```

  - `Archive(NpgsqlDataSource)`: `SaveStationsAsync(IReadOnlyList<ListedStation>, ct)` (a station gone from the list becomes inactive, one that is back becomes active), `SaveDetailsAsync(int id, StationDetails, DateTimeOffset readAt, ct)`, `SaveReadingsAsync(int id, IReadOnlyList<Reading>, DateTimeOffset readUntil, ct)`, `StationsToReadAsync(ct)`
  - `Collection(SourceClient, Archive, TimeProvider, ILogger)`, `RunAsync(ct) -> string` (the outcome)
  - `GET /api/v1/health` gains `last_read_at`: when a station's values were last saved, `null` if never. An old value does not change `status`: the service works, its data are old

One rule covers first load, resume, updates and gaps: for each active station, ask from `max(now − 365 days, read_until − 48 hours)`, or from `now − 365 days` when `read_until` is null, up to now. The 48 hours pick up corrections, and the hour that was not over yet. Both ends are whole hours: a mean of half an hour would replace a good one. A station read in the last 30 minutes is not asked again, so a service that keeps restarting does not insist.

- [x] **Step 1: Write the failing tests:**
  - `Readings_are_saved_corrected_and_removed`: saving the same twice changes nothing; a different value replaces; a `null` deletes the row of that hour; hours not in the answer stay
  - `Readings_and_read_until_are_saved_together`: a failure in the middle leaves neither
  - `The_first_run_asks_for_a_year`: list, details and values; the second run, an hour later, asks for 48 hours and no details
  - `A_run_interrupted_goes_on_from_the_next_station`: refused at the third station, the first two are not asked for a year again
  - `A_week_off_leaves_no_hole`: the interval asked starts 48 hours before `read_until`
  - `A_refusal_stops_the_run_and_erases_nothing`: outcome `refused`, stored values as before
  - `A_station_that_cannot_be_read_is_skipped`: outcome `partial`, the others are read
  - `The_list_is_read_once_a_week`, `A_station_gone_from_the_list_is_not_asked`, and a list empty or less than half as long as before changes nothing
  - `Two_services_do_not_collect_together`: the second run finds the lock and makes no request
  - `Without_the_setting_nothing_is_asked`: the service started with `Collect` false, or the variable `1`, `yes`, empty, makes no request
  - `Health_says_when_the_source_was_last_read`
- [x] **Step 2: Run the tests.** Expected: they fail.
- [x] **Step 3: Implement.** Saving uses arrays (`unnest`) in one transaction with `read_until`: `INSERT … ON CONFLICT … DO UPDATE … WHERE` the value differs, and `DELETE` for the nulls. The lock is `pg_try_advisory_lock` on a connection held for the run. `CollectorService` is a `BackgroundService`: a run at the start, then one 60 minutes after the start of the previous, never two; an exception is logged and waits for the next run, it does not stop the service.
- [x] **Step 4: Run the tests, the style check and the image's smoke test.** Expected: all pass; the smoke test shows 2 migrations.
- [x] **Step 5: Commit** `feat: archive of the measurements, kept up to date`, open the pull request.

### Task 3: `stations` and `series`

Branch `feature/stations-and-series`.

**Files:**
- Create: `src/MeteoVda.Web/Api/{StationsEndpoints.cs,Attribution.cs,Problems.cs}`, `src/MeteoVda.Web/Data/ArchiveQueries.cs`, `bruno/stations/{folder,list-stations,station-series}.yml`, `bruno/openapi/{folder,openapi}.yml`
- Modify: `Service.cs` (OpenAPI document at `/api/v1/openapi.json`, request limit), `README.md`
- Test: `tests/MeteoVda.Tests/{StationsTests.cs,SeriesTests.cs}`

**Interfaces:**
- Produces, used by Task 4: `Attribution`, in every answer as `source: { name, url, licence, note }`; `Problems.Invalid(string detail)` → 400 `application/problem+json`; the request limit
- `GET /api/v1/stations` → active stations by name (made-up numbers):

```json
{ "source": {}, "stations": [ { "id": 1340, "name": "La Thuile - La Grande Tête", "network": "CF",
  "municipality": "La Thuile", "latitude": 45.7, "longitude": 6.9, "elevation_m": 2400,
  "parameters": [ { "name": "snow_depth", "unit": "cm", "last_measured_at": "2026-12-24T14:00:00Z" } ] } ] }
```

- `GET /api/v1/stations/{id}/series?parameter=&from=&to=&step=` → `{ source, station_id, parameter, unit, step, values }`. `from` included, `to` excluded, both ISO 8601 with an offset; at most 366 days
  - `step=hour`: `values: [{ at, value }]`, only the hours measured
  - `step=day`: days of `Europe/Rome`: `[{ date, hours, min, max, mean }]`, for precipitation `[{ date, hours, total }]`; `hours` is how many were measured

- [x] **Step 1: Write the failing tests:**
  - `Stations_have_their_parameters_and_last_measurement`; a station that never measured has an empty list; an inactive one is absent
  - `An_hourly_series_has_only_the_hours_measured`, `from` included and `to` excluded
  - `A_day_is_a_day_of_the_place`: a value at 23:30 UTC belongs to the next day; 29 March 2026 has 23 hours, 25 October 2026 has 25
  - `A_day_of_precipitation_is_a_total`, and a day with no measurement is absent, not 0
  - `Wrong_questions_are_refused`: 400 for an unknown parameter or step, a missing or offset-less instant, `from` not before `to`, 367 days, `wind_direction` with `step=day` (a mean of directions means nothing); 404 for an unknown station
  - `Too_many_requests_are_refused`: over 120 in a minute, 429; `health` is not counted
  - `Every_answer_names_the_source`
- [x] **Step 2: Run the tests.** Expected: they fail, `BrunoCollectionTests` too once the routes exist.
- [x] **Step 3: Implement.** The last measurement of each parameter is one index lookup per station and parameter (`LATERAL … ORDER BY measured_at DESC LIMIT 1`), not a `max` over the table. The request limit is one for the whole service: behind a proxy every client has the same address.
- [x] **Step 4: Run the tests and the style check.** Expected: all pass.
- [x] **Step 5: Commit** `feat: stations and their series`, open the pull request.

### Task 4: `conditions`

Branch `feature/conditions`.

**Files:**
- Create: `src/MeteoVda.Web/Conditions/{ConditionsRules.cs,NearbyConditions.cs,PointConditions.cs}`, `src/MeteoVda.Web/Api/ConditionsEndpoint.cs`, `bruno/conditions/{folder,conditions}.yml`
- Modify: `ArchiveQueries.cs`, `Service.cs`, `README.md`
- Test: `tests/MeteoVda.Tests/{NearbyConditionsTests.cs,ConditionsTests.cs}`

**Interfaces:**
- `ConditionsRules`, constants in one place: `MaxDistanceKm = 15`, `MaxElevationDifferenceMeters = 500`, `Recent = 3 hours`, `MeasuredShare = 0.5`, `SnowMedianHours = 6`
- `NearbyConditions.At(Point point, IReadOnlyList<StationData> stations, DateTimeOffset now) -> PointConditions`: no database and no clock of its own
- `POST /api/v1/conditions`, `{ "points": [ { "lat": 45.7, "lon": 7.3, "elevation": 1500 } ] }` → one entry for each point, in order (made-up numbers):

```json
{ "source": {}, "points": [ {
  "current": {
    "temperature": { "value": -3.1, "unit": "°C", "measured_at": "2026-12-24T14:00:00Z",
      "station": { "id": 1340, "name": "La Thuile - La Grande Tête", "elevation_m": 2400 },
      "distance_km": 4.2, "elevation_difference_m": 310 },
    "snow_depth": null },
  "last_24_hours": {
    "temperature": { "min": -9.4, "max": 3.0, "hours": 24, "station": {}, "distance_km": 4.2, "elevation_difference_m": 310 },
    "precipitation": { "total": 0.0, "hours": 24, "station": {}, "distance_km": 6.0, "elevation_difference_m": -120 },
    "snow_depth_change": { "value": -12.5, "station": {}, "distance_km": 4.2, "elevation_difference_m": 310 } },
  "last_72_hours": {} } ] }
```

Every parameter of `current` and every item of a period is always there, `null` for "no data". `elevation_difference_m` is the station's elevation less the point's.

Rules, each on its own, so two values can come from two stations:

- **Suitable**: active, with coordinates, within 15 km and 500 m of height. A point without elevation is accepted: only the distance is checked and `elevation_difference_m` is `null`. A station without elevation is suitable only for such points.
- **Current**: the nearest suitable station with a value measured in the last 3 hours; its latest.
- **Wind direction** is that of the same station and hour as the speed, or `null`: the source has none when the air is calm, and an older one beside a newer speed would mislead.
- **Period**: the nearest suitable station that measured at least half of the period's hours. `hours` says how many.
- **Snow change**: median of the last 6 hours less median of the 6 hours that end 24 or 72 hours earlier, each with at least 3 values. On a year at station 1340 this moves by 0.6 cm from one hour to the next, against 1.3 for single values; 12 hours would give 0.45 and hide a snowfall for longer.

- [x] **Step 1: Write the failing tests** of `NearbyConditions`, on made-up stations unless said:
  - `The_nearest_suitable_station_is_taken`; at 15.1 km, or 501 m of height, no data; the nearest without the parameter gives way to the next
  - `A_stopped_station_gives_nothing_as_current`: last value 3 hours and 1 minute ago
  - `No_winter_precipitation_is_not_zero`: with `values-1340-end-of-season.json`, `null`; with a second station that measured 0, that one and its 0
  - `The_wind_direction_goes_with_the_speed`: speed 0 now and no direction, 3.8 m/s from 158° an hour ago: speed 0, direction `null`
  - `A_total_says_how_many_hours_it_has`: 12 of 24 hours accepted, 11 not
  - `The_snow_change_ignores_single_wrong_values`: 100 cm for days with one hour at 160 gives 0; with `values-1700-3-days.json` the change is that of the two medians
  - `A_point_without_elevation_is_answered`
- [x] **Step 2: Write the failing tests** of the endpoint:
  - `Points_are_answered_in_order`; one in Milan has every value `null`, status 200
  - `Wrong_points_are_refused`: 400 for none, 51, latitude 91, longitude 181, `NaN`, elevation outside −500..9000, a body that is not JSON; 413 over 64 KB
  - `The_points_are_not_in_the_logs`: with every category at `Trace`, for a good question and for each wrong one, no coordinate in the logs nor in the body of a refusal
  - `Fifty_points_are_answered_within_two_seconds`, on 93 stations with 73 hours of 6 parameters
- [x] **Step 3: Run the tests.** Expected: they fail.
- [x] **Step 4: Implement.** One query reads 78 hours (72 plus the median's 6) of the stations within reach of any point; the rest is arithmetic in memory, distance by haversine. The body is read and checked by the endpoint itself, since the framework's binding logs what it cannot read.
- [x] **Step 5: Run the tests, the style check and the smoke test.** Expected: all pass.
- [x] **Step 6: Commit** `feat: conditions near points`, open the pull request.

---

## After the last task

- An independent review of the four tasks together, against this plan, the spec and the Review Focus.
- **Before the collector is switched on anywhere, the owner says yes.** The first run is 187 requests (the list, then details and a year for each of 93 stations), about 25 minutes; then up to 93 requests every hour, about 9 minutes of every hour, some 2,200 a day.
- Then the deployment.
