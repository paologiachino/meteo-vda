# The page "Dati": what the archive holds — design

Status: approved by the owner on 2026-12-31.

"My call" marks a choice the owner has not made.

## Why

The owner wants to see how much was collected: how far back, from how many stations, which
values, how much space. And the things that are about the data, not about the weather, in one
place: the last reading, "Leggi ora", the thresholds.

## What a person sees

A fourth page in the menu, `/dati`:

1. **In short:** since when, how many stations, how many measurements, how much space.
2. **By type of value:** stations that measure it, first and last measurement, how many.
3. **How far back:** for each type and year a bar, as long as the stations that measured. The
   dark part is the share of the hours measured (my call), or a year with one day would look full.
4. **Space:** the whole database, the measurements, the events, and the growth in a year.
5. **Reading:** the last, the next, "Leggi ora", and the link to "Soglie".

At the end of the other pages only the source and its licence stay, which are always due. The
notice that the data are old stays above the stations. The page of the events has its rules
still, without the link to the thresholds.

## How

- `GET /api/v1/archive`, read-only. No table changes.
- Counting three years, 15 million rows, takes 1.7 seconds on a fast disk with everything in
  memory, and more on a small server. So the counts are kept in memory, and done again after each
  collection; the first visit after a restart waits for them. The answer says when they were done.
- The years are of the place, as the days of the series.
- Growth: the measurements of the last 365 days, or of the time there is if it is 30 days at
  least, at the space that a measurement takes now. An estimate, and called so.

## Approaches

1. **Counts in memory, after each collection** (chosen): nothing to migrate; lost at a restart,
   and done again.
2. A table of counts, kept by the collector: quick after a restart too, but one more thing to
   keep right at each correction of the source.
3. Counted at each visit: always exact, but slow, and anyone could keep the database busy.
