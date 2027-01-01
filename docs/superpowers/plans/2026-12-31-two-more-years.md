# Two more years of measurements — plan

**Spec:** `docs/superpowers/specs/2026-12-31-anomalous-heat-design.md`, "Two more years". One pull request.

Everything of the `CLAUDE.md` holds. No new package, no change to the `Dockerfile`.

- [x] Measure the calculation of the events on three made-up years: over 10 seconds, the other events look at the last part only.
- [x] Migration `0005`: `stations.history_from` (the first instant asked), `history_found` (whether something was there), `history_failures`.
- [x] `Archive.StationsWithoutHistoryAsync`, `SaveHistoryAsync`, `SaveHistoryFailureAsync`.
- [x] `Collection.ReadHistoryAsync`, called by `CollectorService` after the events, when the run ended "done" or "partial".
- [x] Tests: the years asked, the limit of a run, nothing at the first three, nothing at one, a refusal, a station that always refuses, no request once it is complete, an archive that has it already.
- [x] `README.md`, `docs/source-notes.md`.

## Review focus

1. The update of every 4 hours comes first and is not lost because of the history.
2. Old values never move `read_until` back, nor touch the newer ones.
3. A restart halfway goes on from the next station.
4. Without old data the requests stop by themselves, for good.
