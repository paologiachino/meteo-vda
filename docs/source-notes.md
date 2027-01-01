# How the source answers

From two probes, both allowed by the owner: 2026-11-22 (station 1000, Arvier -
Chamençon) and 2026-12-24 (stations 1700 Lago Goillet, 1150 Valnontey and 1340 La
Grande Tête; five requests, none refused). Pieces of the answers are in
[tests/MeteoVda.Tests/Recorded](../tests/MeteoVda.Tests/Recorded/README.md).

## Access

- Every page has a token in a script: `setRequestHeader('X-CSRF-Token', '<40 hexadecimal digits>')`. The token of the list works for the data of any station.
- Data are asked with `POST /str_dataview_get_allparams_data`, a form with `id`, `aggr` (`hh` or `dd`), `from`, `to` (UTC, `YYYY-MM-DD HH:mm:ss`), the headers `X-CSRF-Token` and `X-Requested-With: XMLHttpRequest`, and the cookies of the page.
- **A refusal has status 200**: `{"res":"ERROR csrf check failed","status":403}`. Only `"res":"OK"` with a `data` list is an answer.

## Stations

- `/str_dataview`: table `#table-stations`, a row `tr[data-id]` for each station with id, name and network. 93 stations: 87 `CF`, 6 `Arpa`. It does not say what a station measures.
- `/str_dataview_station/{id}`: tables `table.infos` with municipality, elevation (`Quota`, `1238 m s.l.m.`), latitude and longitude in WGS84. One request for each station, 93 in all.

## Values

`data` has an entry for each parameter of the station, all in one request:
`parameter_id`, `parameter_name`, `parameter_unit`, `parameter_treatment`, and
`station_param_values`, a list of `[milliseconds UTC, value]`. The milliseconds were
`1795348800000` in November and `1797861600000.0` in December: both forms are read.

| Id | Parameter | Unit | `parameter_treatment` |
|---|---|---|---|
| 1 | Temperature | °C | `avg` |
| 2 | Relative humidity | % | `avg` |
| 8 | Snow depth | cm | `avg` |
| 10 | Wind speed (`Vett.`) | m/s | `first` |
| 11 | Wind direction (`Vett.`) | degrees | `first` |
| 93 | Precipitation | mm | `sum` |

Others seen: 5 radiation, 14 pressure, 30, 209, 518 and 519 river level and flow.
Each station has only some: 1700 has no wind, 1150 neither wind nor snow.

- **Step**: one value an hour with `hh`, both ends of the interval included.
- **Length**: a year in one request, 8761 values for each of 8 parameters, 1.8 MB in 6 seconds. No need of blocks. Longer intervals were not tried.
- **The current hour is there already**: at 14:56 UTC the last value was that of 14:00. It may still change, so it must be read again.
- `station_param_cadence_min` was 10 in November and `null` in December: not to be relied on.
- `station_param_values_cum`, the running total of the interval asked, is not needed.

## Missing values

A missing value is `null` at its hour; no hour was absent. A year at station 1340:

- **Whole station off**: 199 hours with nothing at all, up to more than two days in a row.
- **Wind direction** is `null` only when the speed is 0. The reverse does not hold: half of the hours at speed 0 have a direction.
- **Snow depth** is `null` in summer, from late spring to autumn, and for single hours in winter.
- **Precipitation is not measured in winter there**: `null` from 27 October to 31 March, with more than a metre of snow on the ground. In the same days 1700 and 1150 give 0. So `null` is "not measured", never "it did not rain".

## Snow depth is noisy

At 1700, on 24 December, it went from 24 to 45 cm in two hours, after dropping
from 48 to 24 in the previous day, without any precipitation measured. At 1340,
7 of 4781 hourly steps are over 10 cm. The source publishes without validation:
the difference between two single values is not a measure of new snow.

## What this decides

1. The first load is two requests for each station, its page and a year of values: 187 with the list, about 25 minutes with the pauses.
2. The regular update reads the last 48 hours, one request for each station. It overwrites values and also turns a value into missing.
3. `null` is not stored: a missing row is a missing value. The API says "no data", never 0.
4. For precipitation over 24 and 72 hours, a station that measured nothing in the interval is not suitable, and the next one is taken. A total with missing hours says how many.
5. The change in snow depth compares two medians of a few hours, not two single values. How many hours is decided with the archive in hand.

## Not verified

- Whether an hour's mark is its start or its end: the November notes say start, nothing here proves it.
- The limits on the number of requests. The two probes never met one.
- Whether it has the years before the last: only that one was asked. The service finds out by itself (`Collection.ReadHistoryAsync`).
- Whether past values are corrected later, and how late. The same hours asked twice, seconds apart, were identical.
- Gusts: no station of these has a parameter for them.
