# Next reading, and a reading on request — plan

**Spec:** `docs/superpowers/specs/2026-12-31-next-reading-design.md`. One pull request, two commits.

Everything of the `CLAUDE.md` holds. No new package, no migration, no change to the `Dockerfile`.

## Task 1: API

- [x] `Collector/CollectionPlan.cs`: `NextAt` (null: a collection is under way), `WaitAsync(TimeSpan, CancellationToken)`, which ends early after `Start()`; `Start()` is false when nothing was waiting.
- [x] `CollectorService` waits through it, at the start and between the runs.
- [x] `Collection.CanStartAtAsync()`: an hour after the start of the last run, half an hour after a refusal; a run "in the future" (the clock was ahead) does not count.
- [x] `Api/CollectionEndpoints.cs`, `bruno/collection/`, smoke test, `README.md`, `CLAUDE.md`.
- [x] Tests: a request starts the run now and the next is 4 hours after; too soon; twice; not JSON; off; after a refusal; after a restart.

## Task 2: Website

- [x] `core/collection.store.ts`: asks at the start, every 15 seconds while the stations are read or the time of the next has passed, else every 10 minutes, only when the page is seen. At the end of a reading the stations are asked again.
- [x] `shared/collection-status.ts` in the footer; `formatWhen` says "domani".
- [x] Tests, then a look at 375 px and with the keyboard.

## Review focus

1. The service restarts: the next time is still right, and the limit of an hour holds.
2. Somebody presses twice, or two people together: one reading.
3. A page left open for hours: the button comes on by itself, the time shown is never in the past for long.
4. The service does not answer: the footer stays, without this line.
5. The reading was refused: the page says so, instead of silently showing old values.
