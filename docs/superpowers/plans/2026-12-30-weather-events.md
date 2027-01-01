# Natural events — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the website shows the snowfalls, the intense or prolonged rains, the heat out of season and the foehn found in the archive, with thresholds that the owner corrects in a page.

**Architecture:** Pure rules turn the hours of a station into spells, and spells of near stations into events. A calculation runs them on the whole archive after each collection and each change of the thresholds, and stores the result; the API reads what is stored. Two new pages use that API.

**Tech Stack:** ASP.NET Core on .NET 10, Npgsql, PostgreSQL 17, xUnit; Angular 22 (standalone, signals), Tailwind CSS 4, Vitest. No new package.

**Spec:** `docs/superpowers/specs/2026-12-30-weather-events-design.md`

**Scope:** one pull request to `main` for each task, in order: each starts from `main` with the one before merged. The `Dockerfile` does not change; the migrate step applies `0004`.

## Global Constraints

- Everything of the `CLAUDE.md` holds: small tested steps, warnings are errors, no secret, tables only through a new numbered migration, times in UTC, every value with its time and its station.
- No new request to the region's site; tests never call it.
- A missing hour is never a 0.
- The snow's 24 hours, the medians of 6 hours, the 10 cm jump and the foehn's 3 hours and 60% are fixed in `EventRules.cs`; everything else is a threshold.
- Sums and comparisons on `decimal` (`HourValue.Exact()`): 0.1 stored as a real is not quite 0.1. "At least" includes the threshold.
- Days and months are of Europe/Rome.
- Interface in Italian; code, comments and documents in English. Wind in km/h in the pages, m/s in the API.
- No horizontal scroll at 375 px; everything works with the keyboard; colour is never the only sign.
- Checks: `docker compose run --rm tests`; in `frontend/`: `npm run lint && npm run format:check && npm test -- --watch=false && npm run build`.

## Review Focus

1. The collection stopped three days ago during a snowfall: the event is not "in corso", and the page says since when nothing is read (Tasks 3 and 4).
2. A new installation, with an empty archive: "non ci sono ancora misure", not "nessun evento" (Tasks 3 and 4).
3. The owner writes "15,5" as in Italy, or leaves a field empty: the first is 15.5, the second is explained; never a 0 (Task 5).
4. The snow sensor is off for some hours in the middle of a snowfall: one event, not two, and no false amount (Task 1).
5. The service starts before the migration, or with the database down: it does not stop, and the events are calculated when it can (Task 3).

---

### Task 1: Rules for snow and rain

**Files:**
- Create in `src/MeteoVda.Web/Events/`: `HourGrid.cs`, `EventThresholds.cs`, `EventRules.cs`, `NaturalEvent.cs`, `EventGrouping.cs`, `SnowRule.cs`, `RainRule.cs`
- Modify: `src/MeteoVda.Web/Conditions/{MeasuredHours.cs,NearbyConditions.cs}` (the median of the snow and the distance become `internal`, unchanged)
- Test: `tests/MeteoVda.Tests/Events/{SnowRuleTests.cs,RainRuleTests.cs,EventGroupingTests.cs,EventThresholdsTests.cs}`

**Interfaces:**
- Consumes: `HourValue`, `Parameter`, `ConditionsRules`
- Produces:

```csharp
/// The hours of one parameter at one station, one place for each hour (NaN: not measured):
/// 4 bytes an hour, so a year of the whole archive is about 16 MB.
public sealed class HourGrid
{
    public static HourGrid Of(IReadOnlyList<HourValue> hours); // in order of time; empty is allowed
    public DateTimeOffset First { get; }                       // of an empty one: default
    public int Count { get; }
    public DateTimeOffset HourAt(int index);
    public decimal? this[int index] { get; }                   // null: not measured, or outside
    public decimal? this[DateTimeOffset at] { get; }
}

public sealed record StationPlace(int Id, string Name, double? Latitude, double? Longitude, double? ElevationMeters);
public sealed record Amount(string Name, string Unit, double Value, DateTimeOffset At);
/// What one station measured of an event. Amounts[0] is the one that orders the stations.
public sealed record Spell(DateTimeOffset Start, DateTimeOffset End, IReadOnlyList<Amount> Amounts, bool MayBeSnow = false);
public sealed record StationSpell(StationPlace Station, Spell Spell);

public enum EventType { Snowfall, IntenseRain, ProlongedRain, Heat, Foehn }
public enum ElevationBand { Low, Middle, High } // below 1000; 1000 to 2000; above 2000 m
public sealed record NaturalEvent(EventType Type, DateTimeOffset Start, DateTimeOffset End, ElevationBand? Band,
    bool Confirmed, bool WithFoehn, IReadOnlyList<StationSpell> Stations);

public sealed record ThresholdField(string Name, string Unit, double Initial, double Min, double Max, bool Whole);
public sealed class EventThresholds
{
    public static IReadOnlyList<ThresholdField> Fields { get; }   // the 53 of the table below, in its order
    public static EventThresholds Initial { get; }
    public static (EventThresholds? Thresholds, string? Problem) Read(IReadOnlyDictionary<string, double> values);
    public IReadOnlyDictionary<string, double> Values { get; }
    public decimal this[string name] { get; }
    public decimal Heat(ElevationBand band, int month);
}

public static class EventGrouping
{
    /// Spells whose times overlap (an end equal to a start is an overlap), at stations within that
    /// distance, in a chain. Null: any distance. A station without a position is near itself only.
    public static IReadOnlyList<IReadOnlyList<StationSpell>> Group(IReadOnlyList<StationSpell> spells, double? withinKm);
}
public static class SnowRule { public static IReadOnlyList<Spell> Spells(HourGrid depth, EventThresholds thresholds); }
public static class RainRule
{
    public static IReadOnlyList<Spell> Intense(HourGrid rain, Func<DateTimeOffset, decimal?> temperature, EventThresholds thresholds);
    public static IReadOnlyList<Spell> Prolonged(HourGrid rain, Func<DateTimeOffset, decimal?> temperature, EventThresholds thresholds);
}
```

The names of the thresholds, used by the API and by the page:

| Name | Unit | Initial | Min | Max | Whole |
|---|---|---|---|---|---|
| `heat_low_1` … `heat_low_12`, `heat_middle_1` …, `heat_high_1` … (month) | °C | the spec's table | -20 | 45 | no |
| `heat_days` | | 3 | 2 | 10 | yes |
| `heat_stations` | | 3 | 2 | 10 | yes |
| `snow_24_hours` | cm | 10 | 3 | 100 | no |
| `snow_stations` | | 3 | 2 | 10 | yes |
| `rain_1_hour` | mm | 15 | 5 | 100 | no |
| `rain_3_hours` | mm | 30 | 10 | 200 | no |
| `rain_24_hours` | mm | 50 | 20 | 400 | no |
| `rain_72_hours` | mm | 80 | 30 | 800 | no |
| `rain_coldest` | °C | 1 | -5 | 5 | no |
| `distance_km` | km | 20 | 5 | 50 | no |
| `foehn_humidity_lost` | % | 30 | 10 | 60 | no |
| `foehn_humidity_below` | % | 45 | 20 | 60 | no |
| `foehn_temperature_rise` | °C | 3 | 1 | 10 | no |
| `foehn_wind_speed` | m/s | 5 | 2 | 20 | no |
| `foehn_stations` | | 2 | 2 | 10 | yes |
| `foehn_first_month` | | 11 | 1 | 12 | yes |
| `foehn_last_month` | | 3 | 1 | 12 | yes |

Amounts: snow `snow_rise` (cm, at the end). Rain `rain_total` (mm, at the end), then `rain_1_hour` and `rain_3_hours` when intense, `rain_24_hours` and `rain_72_hours` when prolonged: the highest within the hours of the spell, at the last hour of that period.

- [x] **Step 1: Write the failing tests of the thresholds**: 53 fields with different names; `Initial.Heat(Low, 7) == 32`, `Heat(High, 1) == 6`; `Read` gives back `Initial.Values`; a missing name, an unknown one, 45.1 for `heat_low_1`, 2.5 for `heat_days` and NaN each give a problem that quotes the name
- [x] **Step 2: Write the failing tests of the snow.** Depths by hour, from a given hour:
  - `A_snowfall_goes_from_the_lowest_to_the_highest`: 30 hours at 50, one hour each at 52, 54 … 70, 30 hours at 70 give one spell of 20 cm; its start is the last hour whose median is 50, its end the first whose median is 70
  - `Exactly_the_threshold_counts`: from 50 to 60 yes, to 59.9 no
  - `A_jump_that_comes_back_is_not_snow`: 40, 323, 40 give none; 50 then 72 in one hour and steady, none
  - `A_slow_thaw_and_a_steady_depth_give_nothing`
  - `Hours_missing_in_the_middle_do_not_split_it`: the first case with 4 hours missing halfway gives one spell of 20 cm
  - `Too_few_hours_for_a_median_say_nothing`: 2 of 6
- [x] **Step 3: Write the failing tests of the rain**, with a temperature of 10 unless said:
  - `Intense_in_one_hour`: 0, 15, 0 give one spell of that hour, `rain_1_hour` 15; 14.9 gives none
  - `Intense_in_three_hours`: 10, 10, 10 give 30, from the first to the third hour; sums are exact
  - `Prolonged`: 2.5 mm for 20 hours give 50; 79.9 mm in 72 hours, never 50 in 24, give none, 80 gives one
  - `Dry_hours_at_the_ends_are_left_out`, `Overlapping_periods_are_one_spell`, `Two_storms_a_week_apart_are_two`
  - `Snow_in_a_heated_gauge_is_not_rain`: 20 mm at 0.9 °C give none, at 1 °C one
  - `Without_a_temperature_it_may_be_snow`: `null` gives one with `MayBeSnow`
  - `Missing_hours_are_not_zero_nor_rain`: 20, missing, 10 give 30 in 3 hours
- [x] **Step 4: Write the failing tests of the grouping**: 19.9 km together and 20.1 apart; A-B and B-C near with A-C far is one group; same place and times apart are two; no position, alone; any distance with `null`
- [x] **Step 5: Run them.** `docker compose run --rm tests`; expected: they do not compile, then fail
- [x] **Step 6: Implement.** For the snow, `rise(t) = median(t) - median(t - 24 h)`; hours with a rise of at least the threshold and no step over 10 cm in `(t - 30 h, t]` count. Counting hours at most 6 hours apart are one spell. The start is the latest hour of the lowest median in the 24 hours before the first counting one, the end the earliest of the highest median up to the last. For the rain, cold hours are taken out before adding up
- [x] **Step 7: Run everything**, expected: all pass, style check clean
- [x] **Step 8: Commit** `feat: rules for snowfalls and rain`

### Task 2: Rules for heat and foehn, and all together

**Files:**
- Create in `src/MeteoVda.Web/Events/`: `HeatRule.cs`, `FoehnRule.cs`, `EventFinder.cs`
- Test: `tests/MeteoVda.Tests/Events/{HeatRuleTests.cs,FoehnRuleTests.cs,EventFinderTests.cs}`

**Interfaces:**
- Consumes: Task 1
- Produces:

```csharp
public sealed record StationSeries(StationPlace Station, IReadOnlyDictionary<Parameter, HourGrid> Series);
public static class HeatRule { public static IReadOnlyList<NaturalEvent> Events(IReadOnlyList<StationSeries> stations, EventThresholds thresholds); }
public static class FoehnRule
{
    public static IReadOnlyList<Spell> Spells(HourGrid temperature, HourGrid humidity, HourGrid windSpeed, HourGrid windDirection, EventThresholds thresholds);
}
public static class EventFinder
{
    /// All the events, the latest start first; in each, the station with the largest first amount first.
    public static IReadOnlyList<NaturalEvent> Find(IReadOnlyList<StationSeries> stations, EventThresholds thresholds);
}
```

- Heat: start is midnight in Rome of the first hot day, end is midnight after the last. A station's spell goes the same way over its own hot days; amount `highest_temperature` with its hour
- Foehn amounts: `temperature_rise` (°C, at the hour of the highest), `lowest_humidity` (%), `strongest_wind` (m/s), `wind_direction` (°, of the strongest wind, absent when not measured)
- The end of a foehn is looked for from the hour that shows it on: in the recorded night the humidity is still 64% at the start
- `Confirmed` is false only for a foehn with fewer stations than `foehn_stations`. Stations are counted once, also with two spells

- [x] **Step 1: Write the failing tests of the heat** (stations at 600 m unless said):
  - `Three_hot_days_at_three_stations`: 32 °C on 10, 11 and 12 July give one event, `2026-07-09T22:00Z` to `2026-07-12T22:00Z`; two days, two stations, or 31.9 give none
  - `Not_always_the_same_stations`: A B C, B C D, A C D is one event with 4 stations
  - `Each_day_has_the_threshold_of_its_month`: 31 °C from 29 June to 1 July: the last day is not hot, no event; 32 on it, one
  - `Exactly_1000_and_2000_metres_are_of_the_middle`, as in the pages; without an elevation, not counted
  - `The_day_is_of_the_place`: 32 °C at 22:30 UTC of 9 July is of 10 July; the day when the clocks change has its 25 hours
- [x] **Step 2: Write the failing tests of the foehn**:
  - `The_recorded_night`: `values-1340-3-days.json` through `SourceValues` gives one spell, 2026-12-23T21:00Z to 2026-12-24T01:00Z, rise 6.6, lowest humidity 39.7, wind 9.5
  - `Warm_and_dry_without_wind_is_not_foehn`: the same with the wind at 4.9 at most
  - `Only_in_its_months`: the same hours in July give none; months 11 to 3 go across the new year, 1 to 3 do not
  - `It_ends_when_the_wind_stops`: 3 hours below 5 m/s; `when_the_humidity_is_back`: 60; `when_the_measurements_stop`
  - a station without wind or humidity gives none
- [x] **Step 3: Write the failing tests of the whole**:
  - snow at 2 stations gives none, at 3 one, at 3 of which one is 60 km away none
  - rain at one station gives an event; intense and prolonged together, two
  - the temperature for the rain of a station without it is that of the nearest within 15 km and 500 m measured at that hour; none within, `MayBeSnow`
  - foehn at one station is not confirmed, at two is; heat in the same days is `WithFoehn` only if it is confirmed
  - no stations, or stations with nothing, give no events
- [x] **Step 4: Run them**, expected: they fail; then **implement** and run everything, expected: all pass
- [x] **Step 5: Commit** `feat: rules for heat and foehn`

### Task 3: Calculation, tables and `GET /events`

**Files:**
- Create: `src/MeteoVda.Web/Data/Migrations/0004_events.sql`, `src/MeteoVda.Web/Data/EventArchive.cs`, `src/MeteoVda.Web/Events/{EventCalculation.cs,EventCalculationAtStart.cs}`, `src/MeteoVda.Web/Api/EventsEndpoints.cs`, `bruno/events/{folder.yml,list-events.yml}`
- Modify: `src/MeteoVda.Web/{Service.cs,Collector/CollectorService.cs}`, `scripts/smoke-test-image.sh`, `README.md`
- Test: `tests/MeteoVda.Tests/Events/{EventCalculationTests.cs,EventsApiTests.cs}`, `tests/MeteoVda.Tests/CollectionTests.cs`

**Interfaces:**
- Consumes: `EventFinder.Find`, `EventThresholds`
- Produces, for Task 5:

```csharp
public sealed class EventCalculation // singleton
{
    public const int RulesVersion = 1; // raised when the rules in the code change: the next start calculates again
    public Task<bool> IsDueAsync(CancellationToken ct);  // never done, or by other rules
    public Task RunAsync(CancellationToken ct);          // waits for one under way, then does its own
}
```

- Tables: `event_thresholds (id identity, saved_at, thresholds jsonb)`, only added to, the last is in use, none means `Initial`; `events (id identity, type, started_at, ended_at, band, confirmed, with_foehn)`; `event_stations (event_id → events ON DELETE CASCADE, station_id → stations, started_at, ended_at, may_be_snow, amounts jsonb)`; `event_calculations`, one row: `calculated_at`, `rules_version`, `measured_since` (the first hour of the archive, or null)
- The calculation reads and writes in one `RepeatableRead` transaction, under an advisory lock of its own (`CollectorTurn.Lock` shows how), with 2 minutes as the limit of a command
- Produces, for the frontend, latest first:

```json
{ "source": {}, "calculated_at": "2026-12-30T08:10:00+00:00", "measured_since": "2025-12-25T00:00:00+00:00",
  "events": [ { "type": "snowfall", "start": "…", "end": "…", "ongoing": true, "confirmed": true,
    "elevation_band": null, "with_foehn": false, "stations": [ { "id": 1700, "name": "Lago Goillet",
      "start": "…", "end": "…", "may_be_snow": false,
      "amounts": [ { "name": "snow_rise", "unit": "cm", "value": 34, "at": "…" } ] } ] } ] }
```

- `type`: `snowfall`, `intense_rain`, `prolonged_rain`, `heat`, `foehn`; `elevation_band`: `low`, `middle`, `high`. `calculated_at` is `null` before the first calculation
- `ongoing` is decided at the request: `end >= now - ConditionsRules.Recent`; for heat, `end >=` midnight of today in Rome

- [x] **Step 1: Write the failing tests of the calculation**, on the database:
  - `It_replaces_the_events_before`: a snowfall at 3 stations is found; its hours corrected to a steady depth, the next one leaves none, and no orphan in `event_stations`
  - `A_failure_leaves_the_events_before`: with a trigger that refuses the insert, the old events and `calculated_at` stay
  - `Two_at_once_do_not_mix`: two `RunAsync` together, events once
  - `Closed_stations_count_for_their_past`
  - `It_is_due_when_never_done_or_by_other_rules`
  - `At_the_start_it_waits_for_the_tables`: started before the migration, the service answers `/health` with 503 and does not stop; migrated, the events are there after the next attempt (5 minutes on the test's clock)
  - in `CollectionTests`: after a run the events are calculated; if that fails, the run stays `done` and the next one comes after 4 hours
- [x] **Step 2: Write the failing tests of the API**:
  - the answer above, whole, for one snowfall
  - an event that only touches the period is given; one that ends before, not; `type` alone and with a wrong value (`400`); `from` and `to` missing, without offset, inverted, 367 days (`400`), with the messages of `series`
  - `Nothing_is_going_on_when_the_collection_stopped`: end 5 hours ago is `ongoing`, 3 days ago is not
  - an empty archive: `events` empty, `measured_since` null, `calculated_at` not null
- [x] **Step 3: Run them**, expected: they fail; then **implement**. `CollectorService` calls `RunAsync` after a run, in a `try` of its own; the checks of the period move from `StationsEndpoints` to a file both use
- [x] **Step 4: Bruno request, README's table and "How it runs", smoke test**: `events?from=…&to=…` answers 200 and within 30 seconds `calculated_at` is not null (the image knows Europe/Rome)
- [x] **Step 5: Measure a year**: a made-up archive of 94 stations and 365 days in the development database; the time and the memory of a calculation go in the pull request. Over 10 seconds, stop and tell the owner before going on: the spec then wants only the recent part after a collection
- [x] **Step 6: Run everything**, expected: all pass; **commit** `feat: natural events in the API`

### Task 4: Page "Eventi"

**Files:**
- Create: `frontend/src/app/features/events/{events-page.ts,events-page.html,event-text.ts,event-filter.ts}`, `frontend/src/app/core/fake-events.ts`, a `*.spec.ts` for the first, third and fourth
- Modify: `frontend/src/app/{app.ts,app.routes.ts}`, `frontend/src/app/core/{meteo-api.ts,meteo-api.types.ts}`, `frontend/src/app/shared/format.ts`, `scripts/smoke-test-image.sh`, `README.md`

**Interfaces:**
- Consumes: `GET /events`; `Choice`, `format.ts`; `StationsStore.lastReadAt` for the notice of old readings (`StationsStatus`)
- Produces: `MeteoApi.events(from: Date, to: Date): Observable<EventsAnswer>`; types `NaturalEvent`, `EventType`, `EventsAnswer`; route `/eventi`; menu Mappa, Neve, Eventi
- `event-filter.ts`: type (`tutti` at first, `nevicate`, `piogge` for both rains, `caldo`, `foehn`) as `?tipo=`; period (`30 giorni` as `30g`, `3 mesi` as `3m`, `Un anno` at first) as `?periodo=`. The type filters what was already loaded; the period asks again, and an older answer never replaces a newer one
- `event-text.ts`: `eventTitle(event)`, `eventWhen(event, now)`, `eventSummary(event)`, `amountText(amount)`, pure. The exact texts:

| Event | Title | Summary |
|---|---|---|
| snowfall | Nevicata | Fino a +34 cm (Lago Goillet) · 9 stazioni |
| intense_rain | Pioggia intensa | 31 mm in 3 ore (Valnontey) · una sola stazione, da verificare |
| prolonged_rain | Pioggia prolungata | 84,5 mm (Valnontey) · 4 stazioni |
| heat | Caldo fuori stagione · sotto 1000 m | Fino a 34,2 °C (Aosta) · 6 stazioni · con foehn |
| foehn | Foehn / Foehn possibile | Fino a +6,6 °C (La Grande Tête) · una sola stazione |

  Intense rain gives the hour alone, "18 mm in un'ora", when its 3 hours do not add to it. With `may_be_snow` at any station, " · può essere neve". When: "dal 28 dic 14:00" going on, "23 dic 22:00 - 24 dic 2:00" past, "12 ago 17:00-19:00" in one day, whole days for heat ("10-12 lug", the end excluded)

- [x] **Step 1: Write the failing tests** of the texts (every row of the table, one day, two days, another year, going on), of the filter, and of the page: going on first under "In corso"; an event opens from the keyboard on its stations, with values, times and links; filters in the address, wrong ones ignored; empty period "Nessun evento in questo periodo. Le misure partono dal 25 dic 2025."; `measured_since` null "Non ci sono ancora misure in archivio."; `calculated_at` null "Gli eventi non sono ancora stati cercati."; a failed answer with "Riprova", which works; period changed while loading; readings stopped, the notice
- [x] **Step 2: Implement**, tests green. An event is a `<details>` with its summary. At the bottom: "Eventi trovati dalle misure, con regole nostre: non è un avviso ufficiale.", the rules in short, when they were calculated, the source as in every page
- [x] **Step 3: Look at it** in the browser with made-up answers, 375 px and desktop, a foehn of one station and a snowfall of 20
- [x] **Step 4: Run the frontend's checks**; page `/eventi` in the smoke test; **commit** `feat: page of the natural events`

After the merge the owner looks at the events of the real year.

### Task 5: Thresholds, in the API and in the page "Soglie"

**Files:**
- Create: `bruno/events/{thresholds.yml,save-thresholds.yml}`, `frontend/src/app/features/thresholds/{thresholds-page.ts,thresholds-page.html,threshold-form.ts}`, a `*.spec.ts` for the first and the last
- Modify: `src/MeteoVda.Web/{Api/EventsEndpoints.cs,Data/EventArchive.cs,Events/EventCalculation.cs}`, `frontend/src/app/{app.routes.ts,core/meteo-api.ts,core/meteo-api.types.ts,features/events/events-page.html}`, `CLAUDE.md`, `README.md`, the spec (status)
- Test: `tests/MeteoVda.Tests/Events/ThresholdsApiTests.cs`

**Interfaces:**
- Consumes: `EventThresholds.Fields`, `Read`, `EventCalculation`
- Produces: `EventCalculation.SaveAsync(EventThresholds thresholds, long? basedOn, CancellationToken ct) -> (SaveOutcome Outcome, …)`, `SaveOutcome { Saved, Unchanged, Changed, Busy }`: it does not wait for a calculation under way, and adds the version and replaces the events in the same transaction

```json
GET  { "id": 7, "saved_at": "…", "fields": [ { "name": "heat_low_1", "unit": "°C", "value": 15, "initial": 15,
         "min": -20, "max": 45, "whole": false } ],
       "changes": [ { "saved_at": "…", "name": "snow_24_hours", "from": 10, "to": 12 } ] }
PUT  { "based_on": 7, "values": { "heat_low_1": 15, "…": 0 } }
200  { "id": 8, "before": { "snowfall": 9, "…": 0 }, "after": { "snowfall": 6, "…": 0 } }
```

- `id` and `saved_at` are `null`, and so `based_on`, while the initial values are in use. `changes`: the latest 100. `before` and `after`: the five types, over the last 365 days
- Nothing changed: `200` with the same `id`, no new version

- [x] **Step 1: Write the failing tests of the API**:
  - the initial values, then a save: the events change with it, the change is in the history with from, to and time, and the table keeps both versions
  - `400` with the name of the field for each problem of `Read`, and nothing saved; `409` with an old `based_on`; `503` while another calculation has the lock; two saves at once, one wins
  - a calculation that fails leaves thresholds and events as they were (`500`)
  - `text/plain` and a form are `415`, a body over 64 KB is `413`; the answer to an `OPTIONS` from another origin has no `Access-Control-Allow-*`
- [x] **Step 2: Implement**; run the tests, expected: all pass. The Bruno `PUT` sends `{"based_on": null, "values": {}}` and expects 400
- [x] **Step 3: Write the failing tests of the page**:
  - `threshold-form.ts`: "15,5" and "15.5" are 15.5; empty, "abc", out of the limits or with decimals where `whole` give the text "Da -20 a 45", "Serve un numero" or "Serve un numero intero"; the wind goes from m/s to km/h and back without changing what was not touched (5 stays 5, not 4.999)
  - page: groups Caldo, Neve, Pioggia, Foehn, Distanza; "Salva" is off with a mistake or without changes; after it, "Nevicate: da 9 a 6" for each type; "Valori iniziali" fills in without saving; `409` "Le soglie sono state cambiate da un'altra pagina" with "Ricarica"; `503` "Un calcolo è in corso, riprova tra poco"; leaving with unsaved changes asks first; the changes, "30 dic 9:12 · Neve in 24 ore: da 10 a 12 cm"
- [x] **Step 4: Implement**, tests green: route `/soglie`, link from the events page, `inputmode="decimal"`; the heat as a table of months and bands, on a phone a month at a time
- [x] **Step 5: Look at it** in the browser, 375 px and desktop, with the keyboard only
- [x] **Step 6: Documents.** In `CLAUDE.md`, rules: "read-only (but `POST /stations/{id}/read`, …, and `PUT /events/thresholds`, which saves the thresholds of the events)"; "Settings only from `METEO_VDA_*` environment variables; the thresholds of the events are data, changed in the page". In the README the endpoints and the page; in the spec "built"
- [x] **Step 7: Run everything**, both parts and the image's smoke test; **commit** `feat: thresholds of the events`
- [ ] **Step 8: Final review** of the whole against the spec, then the owner corrects the thresholds on the real data
