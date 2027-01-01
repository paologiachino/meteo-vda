# meteo-vda: natural events, design

Status: approved by the owner on 2026-12-30, built. The thresholds are still to be
corrected on the real archive. It follows the
[API's design](2026-12-24-weather-api-design.md) and the
[website's](2026-12-25-weather-website-design.md).

"My call" marks a choice the owner has not made: approving this document confirmed it.

## Intent

A section of the website that finds the natural events in the measurements by itself:
snowfalls, intense or prolonged rain, heat out of season, foehn. My reading of the why,
which the owner accepted: to see again what happened, and to know the state of the mountain
before a day out.

Decided by the owner on 2026-12-30:

- snowfalls and heat need several stations that agree; rain can be of one site only;
- heat is compared with the season, not with one threshold for the whole year;
- in winter, foehn is looked for, with the wind data too;
- the thresholds are configuration: they change over time and are entered by hand, in a
  page "Soglie" of the website. It is an **exception to the read-only API**.

## Goals

- The events of the last year and those going on, each with its stations, values and times.
- Thresholds corrected by hand, with the effect on the events seen at once.
- The same events in the API, for the other clients.

## Non-goals of this version

- Alerts and notifications: the source is read every 4 hours, so this is a diary.
- Forecasts, avalanche risk, wind storms, cold, drought.
- Thresholds computed from the archive: one year does not say what is normal.
- A login. Who changed a threshold is not known.

## Anti-goals (a failure even if it works)

- A sensor's jump shown as a snowfall, or a broken rain gauge shown as a sure storm.
- Snow melted in a heated gauge called rain.
- A missing hour counted as 0.
- An event read as an official warning, or its thresholds as official ones.
- Events and thresholds that do not match each other.

## Constraints

- Only what is in the archive: hourly values, no gusts. No new request to the region's site.
- Temperatures are means of an hour: a day's highest is a little below the true maximum.
- Few stations measure the snow (34 on 2026-12-25), and not all measure the wind.
- Data without validation, licence CC BY 4.0: named on the pages as everywhere.
- On a private network, no login, as today.

## Approaches

Where the thresholds are entered:

| Approach | For | Against |
|---|---|---|
| **1. A page of the website** (chosen by the owner) | A change is seen at once on the real data, which the first values need | The API writes; without a login, anyone who reaches it can change them |
| 2. A file in the repository | Simple, with Git's history | A release for each attempt |

An environment variable was left out: about 50 numbers do not fit in one.

When the events are found (my call):

| Approach | For | Against |
|---|---|---|
| **1. After each collection and each change of the thresholds, and stored** | Pages open at once; events and thresholds always match | Two tables more, a calculation of some seconds |
| 2. At each request | Nothing to store | Millions of values read each time a page opens |

## How the events are found

All the numbers in bold are thresholds, changed in the page; the others are fixed in one
place of the code. All are starting values of mine, neither official nor tried on the
real archive.

First each station by itself gives its **episodes**: a start, an end and an amount. Then
the episodes of different stations become one event when their times overlap and the
stations are within **20 km**: A with B and B with C are one event, also if A and C are
farther apart. Foehn has no limit of distance, since it takes the whole region. Heat goes
by elevation band. Stations now inactive count too, for the time they measured.

A missing hour is never a 0. Rain with missing hours can only be more than what was
measured, so what passes the threshold is valid; an event that was missed cannot be known.

### Snowfall

- An hour counts when the snow is at least **10 cm** higher than 24 hours before, between
  medians of 6 hours, as in `ConditionsRules`.
- It does not count if in the hours compared (30) the sensor jumped: the "salto sospetto" of
  the snow page, a change of more than 50 cm from one hour to the next. Up to them it is snow at
  once. When most of a change of more than 10 cm, also of a larger one, goes away within 6 hours,
  the values in between are left out and there was no jump: the next calculation corrects the
  event, or takes it away. Behind missing hours the limits are never less than 5 cm for each.
  (Changed on 2027-01-01: before, each change of more than 10 cm was a jump, also when it was snow.)
  The archive and the charts keep what was measured.
- Those 50 cm were chosen by the owner on the archive, on 2027-01-01 (20 at first). In three
  years and 38 stations, 11 rises over 20 cm stayed. In three of them, of 22, 45 and 48 cm, most of the
  stations within 20 km rose too; in seven, from 22 to 38 cm, one at most; the last is over 100 cm.
  So the size does not tell the snow from the sensor, and 30 or 40 would leave out the two
  largest snowfalls. A station alone makes no event; in the snow page such a rise is not marked.
- The episode goes from the lowest median of the 24 hours before the first counting hour to
  the highest reached while they last; some hours of silence of the sensor do not end
  it, nor does less than 10 cm more soon after it make another. The amount is the difference;
  with it goes the median at the end, all the snow on the ground.
- The event needs at least **3** stations. With fewer there is no event.

### Rain

- **Intense**: at least **15 mm** in 1 hour, or **30 mm** in 3.
- **Prolonged**: at least **50 mm** in 24 hours, or **80 mm** in 72.
- The episode joins the overlapping periods over the threshold, without the dry hours at
  its ends. The amounts are its total and its highest 1, 3, 24 or 72 hours.
- Hours colder than **1 °C** at the station are not rain. If it does not measure the
  temperature, the nearest that does within the limits of `ConditionsRules` (15 km, 500 m of
  height) decides. If there is none the hour counts, and the event says it may be snow.
- One station is enough, and the event says "una sola stazione": it may be the gauge.
- A storm can be both intense and prolonged: two events, since they say different things.

### Heat out of season

Replaced on 2027-01-01 by the heat against [each station's normal](2026-12-31-anomalous-heat-design.md):
no bands, no months, and one percentage in "Soglie".

- For each month and elevation band (below 1000, 1000 to 2000, above 2000 m)
  there is a threshold for the day's highest temperature. The day is of Europe/Rome.
- A day is hot in a band when at least **3** of its stations reach the threshold, not
  always the same ones. The event is at least **3** hot days in a row, one event for each
  band. A day takes the threshold of its own month.
- A station without an elevation does not count.
- If a foehn falls in the same days, the event says "con foehn".

Starting values, in °C, estimates to be corrected:

| | Jan | Feb | Mar | Apr | May | Jun | Jul | Aug | Sep | Oct | Nov | Dec |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Below 1000 m | 15 | 17 | 21 | 25 | 28 | 31 | 32 | 32 | 28 | 24 | 18 | 15 |
| 1000-2000 m | 12 | 13 | 16 | 19 | 22 | 26 | 27 | 27 | 23 | 19 | 15 | 12 |
| Above 2000 m | 6 | 7 | 9 | 11 | 14 | 18 | 20 | 20 | 17 | 13 | 9 | 6 |

### Foehn

- From **November** to **March**, at stations that measure temperature, humidity and wind.
- It begins when, within 3 hours, the humidity loses at least **30 points** and falls below
  **45%**, the temperature rises by at least **3 °C**, and the wind reaches **5 m/s**
  (18 km/h in the page). The start is the first hour after the one compared with, the
  nearest that shows the change.
- It ends at the last hour with that wind, when 3 hours follow without it, when the humidity
  is back at 60%, or when the measurements stop.
- The amount is the rise in temperature, from the hour compared with to the highest of the
  episode, with the lowest humidity and the strongest wind.
- In a same hour at least **3** stations see it, in at least **2** zones of the maps, with at most
  **500 m** of elevation between the lowest and the highest of them. Less than that is not an event:
  one station alone gave too many that were not foehn. Who saw it then at another elevation is in the
  event too. A station without an elevation does not count, one out of the zones is of no zone.
- A foehn of only one valley is then not seen: the number of zones can be lowered to 1.
- The direction is shown and excludes nothing. The region's
  forecasts link foehn to northerly winds at height (from the summary of a web search, the
  bulletins were not read), but near the ground the wind follows the terrain: in the case
  below it came from the south-west.

The wind is what tells foehn from the mild dry air of a winter high pressure.
[MeteoSwiss](https://www.meteoswiss.admin.ch/weather/weather-and-climate-from-a-to-z/foehn-index.html)
has thresholds for each station, and also uses the gusts, which the source does not give,
and the comparison with a station on the ridge, which can come later.

Tried on the only recorded case, station 1340 in `values-1340-3-days.json`: from 20:00 to
23:00 UTC of 23 December, in the dark, from -7.2 to -2.8 °C and from 91 to 41% of humidity,
with wind up to 9.6 m/s. The rule gives one episode, from 21:00 to 01:00. One station of one
night proves little: it is a test, not a calibration.

### Going on

An event is "in corso" when it reaches the last 6 hours (`ConditionsRules.Recent`); heat, when
its last hot day is today or yesterday.

## The calculation

- After each collection that saved something, after each change of the thresholds, and at
  the start of the service if it was never done or the rules in the code have changed. With
  the collection off the last two still work. A station read on request waits for the next
  collection.
- Every event is found again from the whole archive, and replaces the ones before in one
  transaction: readers see the old ones or the new ones. One calculation at a time.
- An event has no lasting number: a late correction of the source can move or remove it.
- If it fails after a collection, the events before stay with their time, the log says why,
  and the collection is not touched.

## API

- `GET /events?from=&to=&type=`: the events that touch the period, 366 days at most, the
  latest first; `type` is optional. For each: type, start, end, whether it is going on,
  band and "with foehn" (heat), "may be snow" (rain), and
  the stations with their name, elevation, start, end and amounts, each with its unit and time. Also
  when the events were calculated.
- `GET /events/thresholds`: the thresholds in use, the starting ones, the limits of each, and
  the changes made, with their dates.
- `PUT /events/thresholds`: all the thresholds together. It checks them, saves them and finds the
  events again, then answers. All or nothing: if the calculation fails, nothing is saved.
  `400` out of the limits, with which one; `409` somebody saved others meanwhile; `503` a
  calculation is under way.

Protection of the `PUT`, without a login:

- a range for each number (table below) and a list of fields: nothing else can be written;
- JSON only and no CORS headers, so that another website open in the same browser cannot send it;
- every change is kept, none is overwritten.

| Threshold | Limits |
|---|---|
| Heat, each month and band | -20 to 45 °C |
| Heat, days in a row; stations | 2 to 10; 2 to 10 |
| Snow in 24 hours; stations | 3 to 100 cm; 2 to 10 |
| Rain in 1, 3, 24, 72 hours | 5 to 100, 10 to 200, 20 to 400, 30 to 800 mm |
| Coldest rain | -5 to 5 °C |
| Distance between stations | 5 to 50 km |
| Foehn: humidity lost; below | 10 to 60 points; 20 to 60% |
| Foehn: temperature rise; wind | 1 to 10 °C; 2 to 20 m/s |
| Foehn: stations together; zones | 2 to 20; 1 to 10 |
| Foehn: first and last month | any, also across the new year |

The day it is reachable from the internet, the `PUT` needs a login first.

## Pages

### Events (`/eventi`, "Eventi" in the menu)

    IN CORSO
    Nevicata                              dal 28 dic, 14:00
    Fino a +34 cm (Lago Goillet) · 9 stazioni

    PASSATI
    Foehn                                 23 dic, 22:00 - 24 dic, 02:00
    Fino a +6,6 °C (La Grande Tête) · 3 stazioni

(The snowfall is made up, and so are the other stations of the foehn.)

- Those going on first, then the others from the latest. Filter by type and by period: 30
  days (at first), 3 months, a year. Both are in the address. Each type has its sign, in
  the filter and in the list; the two rains share one.
- An event opens in its place on the table of its stations, the largest first, with values,
  times and the link to each station's page.
- Before them, for a snowfall and a heat, how much it was at each elevation: slices of 500 m,
  the highest first, each with the middle value of its stations, so that a sensor that jumped
  does not move it, their range and how many they are. Snow of two moments of an event at a
  station adds up. Only the stations of the event count: one with little snow is not there,
  and the page says so.
- At the bottom, in plain words: the rules with the thresholds in use, the link to "Soglie",
  "non è un avviso ufficiale", and when the events were calculated.
- No events: it says so, and since when there are data.

### Thresholds (`/soglie`, from the events page, not in the menu)

- One group for each type. The heat is the table of months and bands; on a phone, a month at
  a time. Wind in km/h.
- A wrong number is explained beside its field. "Salva" waits for the new events, then says
  how many of each type there are in the last year, before and after.
- "Valori iniziali" fills in the fields; it is saved only with "Salva".
- The changes made: date, threshold, from which value to which.

## Changes to what exists

- Migration `0004`: events, their stations, versions of the thresholds, last calculation. The
  service's role already reads and writes rows of new tables.
- `CLAUDE.md`: the read-only rule gets its second exception, `PUT /events/thresholds`, and the
  thresholds of the events are named beside the settings that come only from the environment.
- `README.md` and `bruno/`: the three endpoints. The request that writes is sent with invalid
  values, so that running the whole collection changes nothing.

## Testing

- Rules, without a database: a jump that comes back; snow at 2 stations and at 3; 3 stations
  too far apart; rain at 1 station; snow in a heated gauge; missing hours; hot days across two
  months; two hot days; warm and dry without wind; foehn at too few stations or zones, or too far apart in elevation; a change of legal
  time; the recorded case.
- On a real PostgreSQL: events replaced as a whole, a failed calculation that changes nothing,
  two saves at once, limits, history, a form that is not JSON.
- Pages with made-up answers: going on, empty, one station, a refused save. Never the region's
  site.

## Delivery

Small pull requests to `main`:

1. Rules for snow and rain.
2. Rules for heat and foehn.
3. Tables, calculation after the collection, `GET /events`, with the starting values.
4. Page "Eventi".
5. Thresholds: `GET`, `PUT` and page "Soglie".

After 4 the owner looks at the events of the real year; after 5 corrects the thresholds.

## Left to the builder

- Shape of the tables, names in the code, how the values are read without weighing on memory.
- Time of a calculation on a year of data, to be measured: beyond about 10 seconds, only the
  recent part is done after a collection. Measured on 94 made-up stations with six parameters
  (4.9 million values): 3 seconds with the rows in order on the disk, 6 with them scattered,
  and a peak of about 200 MB. So always the whole archive.
- Look of the pages, within the one they have.
