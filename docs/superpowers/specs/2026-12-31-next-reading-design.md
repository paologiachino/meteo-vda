# Next reading, and a reading on request — design

Status: approved by the owner on 2026-12-31.

## Why

The service reads every station every 4 hours, and only its log says when the next
time is. The owner wants to see it in the website, and to have the stations read
sooner when it is needed.

## What a person sees

At the end of every page, after "Ultima lettura":

- `Prossima lettura: oggi 16:15.` and the button "Leggi ora";
- while the stations are read: "Lettura in corso, di solito ci vogliono circa 8 minuti." It goes on
  also if the page is closed; one left open shows the new values by itself at the end;
- too soon: "Si può leggere di nuovo dalle 13:15.", with the button off;
- the last one was refused by the source, or failed: it says so;
- the collection is off: "La lettura automatica è spenta.", without a button.

## Rules

- A whole reading at most once an hour, from the start of the last one, also an automatic
  one: the measurements are hourly. The limit is in the service.
- The next automatic one is 4 hours after the start of the last, whoever started it.
- After a refusal of the source, also of a single station, nothing for half an hour, as before.
- One request at a time, with the same pauses: it is the same collection, only sooner. The
  events are found again after it.
- Only when a person presses the button: no page asks by itself.
- There is no login: whoever reaches the service can press it. At worst, a reading every
  hour, about 2200 requests a day instead of 560. The request must be JSON, which another
  website open in the same browser cannot send.

## API

- `GET /collection`: `enabled`, `running`, `next_at`, `can_start_at`, `last_read_at`,
  `last_outcome`.
- `POST /collection`, with `{}`: `202` with the same answer, also when it was already under
  way; `415` it is not JSON; `429` too soon; `503` the collection is off.

## Approaches

1. **Wake the collector that is waiting** (chosen): one loop does all the collections, so two
   can never overlap and the 4 hours start again by themselves.
2. A collection of its own for the request: simpler to start, but the automatic one would
   come at its old time, even a few minutes later.
3. A row in the database that the collector looks for: needed only with several services,
   and it answers late.

No new table: what is known of the last collection is already in `collector_runs`, and
when the next one is belongs to the service that is waiting.
