# Heat against each station's normal — design

Status: approach approved by the owner on 2026-12-31, built on 2027-01-01 once the years were in the
archive. It replaces "Heat out of season" of the
[events' design](2026-12-30-weather-events-design.md).

"My call" marks a choice the owner has not made.

## Why

One threshold for each month and band puts together stations with 1000 m between them. A
day was hot when the third hottest of about 20 stations reached it, so the lowest ones
decided: at 35 °C a station at 900 m never counts, however strange its day is. The owner
found the thresholds too high, and asked for a better analysis, with two more years of data
at most, and for a value at each elevation.

## Rule

- A day is hot **at a station** when its highest temperature is over the **90%** of those of
  the same station in the same days of the year, 15 before and 15 after, in the **other**
  years of the archive.
- The other years only (my call): compared also with its own year, a spell of three weeks
  would be its own normal, since of 93 days 9 at most can be over the 90%. Also the
  [warm spell index](https://search.r-project.org/CRAN/refmans/ClimInd/html/wsdi.html), from
  which the 90% comes, leaves out the year it looks at.
- It needs two other years, at least 40 days with 18 hours measured each. A station with less
  does not count: one year does not say what is normal.
- An event: at least 3 days in a row, each hot at 3 stations or more. One for the whole
  region, no more one for each band.
- For each station the highest temperature and how much it is over its normal, the mean of
  the days it is compared with. The page tells both at each elevation.
- The strength of the event, which orders the stations and colours the map, is how much it is
  over the normal: by the temperature alone the bottom of the valley would always be the
  darkest. The steps of the colours, 6, 8 and 10 °C, are an estimate (my call), as the thresholds.
- The elevation of a station does not count any more, and `elevation_band` is no longer in the API.
  The column `band` stays in the table, empty: a version of the service before this one reads it.
- "Soglie" has the percentage in place of the 36 temperatures. The changes already made to
  those stay in the history of the thresholds, and are not shown.

**To be corrected on the archive:** "3 stations" was of about 20 in a band, and is now of all of them,
about 95. On made-up temperatures, which go together in the region as the real ones may, it gives 15 to 20
events a year, and 30 stations 7. The initial value stays the one approved; "Soglie" now lets it go up to
50, and says how many events there were before and after.

**What it cannot say:** a normal is of 30 years, and these are 3. The page says "rispetto agli
altri anni in archivio".

## Two more years

- After a collection that ended well, each active station is asked for the year before the
  first it has, until three years ago: two requests for each, about 190 in all.
- 50 in a run at most (my call): about 9 minutes more, for four runs. One at a time, with
  the usual pause.
- It is not known whether the source has them: the longest interval tried is the last year.
  If the first three stations have nothing, or do not answer well, no other is asked. One
  alone could be new, or out of order.
- A station with nothing in a year is not asked for the one before. One that refuses, or
  answers in an unknown form, is left alone after three times.
- A refusal ends it until the next collection, and stops the readings on request for half an
  hour, as always. The collection itself has already ended well.
- All the parameters are kept, since they come in the same answer: about 1 GB more, an
  estimate. The other events are found in those years too: on three made-up years (14.7
  million values, 1.4 GB) the calculation takes 7 seconds with the rows of a station near each
  other on the disk, as they are written here, and 53 with all of them scattered, with a peak
  of 270 MB. If the real one gets slow, only the temperature needs all the years.

## Approaches

1. **Each station with its own normal** (chosen): right at every elevation, one number to
   correct; it needs years of data.
2. Thresholds for each month and 500 m: 72 numbers, and stations in the shade and in the sun
   still together.
3. A threshold for each month at sea level, less 6.5 °C each 1000 m: few numbers, but in
   winter the bottom of the valley is colder than the slopes.

## Delivery

1. The two more years. The owner merges it, and looks at what the source gave.
2. The rule, a higher `RulesVersion`, the page and "Soglie", once the years are there.
