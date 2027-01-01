# Weather service, skeleton and probe — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A .NET service that builds, migrates its database, runs in a container and answers `/api/v1/health`; and notes, with recorded answers, on how the region's site gives its data.

**Architecture:** One ASP.NET Core application with two commands: `migrate` (one-off, migrator role) and the default one, which serves with a role that only reads and writes rows. Migrations are numbered SQL files inside the assembly. The probe is a separate script, run by hand once.

**Tech Stack:** .NET 10, ASP.NET Core, Npgsql, PostgreSQL 17, xUnit v3, Bruno, Docker, GitHub Actions.

**Spec:** `docs/superpowers/specs/2026-12-24-weather-api-design.md`

**Scope:** steps 1 and 2 of the spec's delivery. Steps 3 to 6 (client, archive, API) get their plan after the probe: the shape of the answers, the longest interval and the time step decide the client and the first load. Step 7, the deployment, is planned elsewhere.

**Supersedes:** `2026-11-22-meteo-vda.md`, the Python plan, which stays for its history.

## Global Constraints

- .NET 10, no Orchard, no PostGIS. Warnings are errors, nullable enabled, versions only in `Directory.Packages.props`, NuGet audit on.
- Settings only from `METEO_VDA_*` environment variables; no secret in the repository.
- The API is under `/api/v1`, read-only, JSON with `snake_case` names, each endpoint with a Bruno request.
- Tests never call the region's site.
- Requests to the source: one at a time, 5 seconds apart, never without the owner's explicit yes for the probe.
- No session token, cookie or CSRF value in the repository or in the logs.
- Times in UTC.
- Code, comments, commits and docs in English. Work on a branch, pull requests to `main`.

## Review Focus

1. The service started before the migrate step: it must say it is not healthy, not fail later on a missing table (Task 1).
2. Two migrate steps at once: each migration is applied once (Task 1).
3. A migration that fails halfway: nothing of it stays, and the exit code is not 0 (Task 1).
4. The database down while the service runs: `health` answers 503 within a few seconds, without connection details (Task 1).
5. The source answering with a login or error page and status 200: the probe says so instead of recording it as data (Task 2).

---

### Task 1: Skeleton

Branch `feature/skeleton`, one pull request.

**Files:**
- Create: `MeteoVda.slnx`, `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, `.gitignore`, `.dockerignore`, `.env.example`, `CLAUDE.md`; the shared ones as in the Zonedose repository, without the Orchard parts
- Create: `src/MeteoVda.Web/{MeteoVda.Web.csproj,Program.cs,Settings.cs}`, `src/MeteoVda.Web/Data/Migrator.cs`, `src/MeteoVda.Web/Data/Migrations/0001_schema_versions.sql`, `src/MeteoVda.Web/Api/HealthEndpoint.cs`
- Create: `docker-compose.yml`, `docker/dev/postgres-init/10_meteo_vda.sh`, `Dockerfile`, `scripts/smoke-test-image.sh`, `.github/workflows/ci.yml`
- Create: `bruno/` with the collection, a `Local` environment and `health/health.yml`
- Modify: `README.md`
- Test: `tests/MeteoVda.Tests/{MeteoVda.Tests.csproj,DatabaseFixture.cs,MigratorTests.cs,HealthTests.cs,BrunoCollectionTests.cs}`

**Interfaces:**
- Produces:
  - `record Settings(string? Connection, string? MigrationConnection)`, `Settings.FromEnvironment()`: `METEO_VDA_DB_CONNECTION`, `METEO_VDA_DB_MIGRATION_CONNECTION`; a missing one that the command needs stops the start with its name
  - `Migrator(NpgsqlDataSource dataSource, IReadOnlyList<Migration> migrations)`; `record Migration(int Version, string Name, string Sql)`; `Migrator.Embedded -> IReadOnlyList<Migration>`; `ApplyAsync(ct) -> int` (how many were applied); `PendingAsync(ct) -> int`, which needs only the app role
  - table `schema_versions(version int PRIMARY KEY, name text NOT NULL, applied_at timestamptz NOT NULL)`
  - `GET /api/v1/health`: 200 `{ "status": "ok" }`; 503 `{ "status": "migrations_pending" }` or `{ "status": "database_unavailable" }`. The time of the last reading of the source is added with the collector

Development uses port 8090 for the service and 5433 for the database, so it can run beside Zonedose. `10_meteo_vda.sh` creates the database `meteo_vda_dev`, the role `meteo_vda_dev_migrator` that owns it and `meteo_vda_dev_app`, with default privileges to read and write the rows of the migrator's tables and no right to create any.

- [x] **Step 1: Create the solution, the projects and the development database.** Run: `docker compose up -d --wait db`. Expected: `db` is healthy.
- [x] **Step 2: Write the failing tests.** Each database test uses its own schema (`Search Path` in the connection), dropped at the end, so the classes run side by side:
  - `Migrations_are_applied_once_in_order`: the first `ApplyAsync` returns the number of migrations, the second 0, `PendingAsync` 0
  - `Two_migrators_at_once_apply_each_migration_once`: two `ApplyAsync` started together return numbers that add up to the total
  - `A_failed_migration_leaves_nothing`: with a second migration that creates a table and then divides by zero, `ApplyAsync` throws, the table does not exist, version 1 stays recorded, version 2 does not
  - `The_app_role_cannot_create_tables`: `CREATE TABLE` as the app role fails with SQLSTATE `42501`
  - `Health_is_ok_after_the_migrations`, `Health_says_when_migrations_are_pending`, `Health_answers_503_without_a_database` (a connection to a closed port: answer within 5 seconds, with neither host nor user name in the body)
  - `BrunoCollectionTests`: every route of the application has a Bruno request
- [x] **Step 3: Run the tests.** Expected: compile errors, then failures.

```bash
docker compose run --rm tests
```

  (`tests` is a Compose profile service: the SDK image, the repository mounted, the NuGet cache in a volume, the two test connections set.)
- [x] **Step 4: Implement.** `ApplyAsync` holds `pg_advisory_lock` on one connection for the whole run, creates `schema_versions` through migration 1, and applies each migration and its row in one transaction. `Program.cs` with `migrate` applies them and exits 0, or 1 on failure. The health query has a 3 second timeout.
- [x] **Step 5: Run the tests and the style check.** Expected: all pass, none skipped, no change needed by `dotnet format`.
- [x] **Step 6: Build the image and run the smoke test:** migrate step, service with the app role, `health` 200. The image runs as a non-root user. Expected: `scripts/smoke-test-image.sh` exits 0.
- [x] **Step 7: CI** with the jobs Structure check, Build and test, Docker image, Secret scan, as in Zonedose, with `postgres:17`.
- [x] **Step 8: Commit** `feat: service skeleton with migrations and health`, open the pull request. Expected: all four jobs pass.

### Task 2: The probe

Branch `feature/source-probe`, one pull request, after Task 1 is merged. **Stop before Step 3 and ask the owner for an explicit yes**: it sends about ten requests to the region's site.

**Files:**
- Create: `scripts/probe-source.py` (Python standard library only, a one-off tool, not part of the service), `scripts/test_probe_source.py`, `docs/source-notes.md`, `tests/MeteoVda.Tests/Recorded/` (answers)
- Modify: `.gitignore` (`probe-output/`)

**Interfaces:**
- Produces, for the next plan: recorded answers without tokens, and `docs/source-notes.md` with the answers to the questions below.

**Reduced on 2026-12-24**: the branch `feat/meteo-vda-service` has the notes and
the answers of a probe made on 2026-11-22 for station 1000. It settled the token,
the shape of the answers, the hourly step, UTC, a whole year in one request, where
coordinates are, and what a refusal looks like. Left to see: snow, wind, missing
values. So Step 2 asks only for the list of stations, 3 days of at most three
stations until one has both snow and wind, and a year of that one: at most five
requests. The notes of Step 4 take in those of November.

- [x] **Step 1: Write the failing tests** of the script's pure functions, on synthetic text:
  - `find_token(html)` returns the CSRF value, and `None` for a page without it
  - `looks_like_data(content_type, body)` is false for an HTML page with status 200
  - `scrub(text, secrets)` leaves none of the token and cookie values
- [x] **Step 2: Implement** the script: identify itself with a generic client name and no personal contact, one request at a time, 5 seconds apart, stop at the first refusal, save to `probe-output/` (ignored by git). For one station with temperature, precipitation, snow and wind it asks for: the station page; hourly values of 2 days; daily values of 30 days; hourly values of 31, 92 and 365 days, stopping at the first length refused; one day a year ago; one invalid interval. Run `python3 scripts/test_probe_source.py`. Expected: pass.
- [x] **Step 3: With the owner's yes, run it once.** Expected: at most ten requests, each with its status, size and time in the output.
- [x] **Step 4: Write `docs/source-notes.md`**, answering: the fields of each answer, with units; how a missing value looks; the longest interval; the real step of `hh`; whether 365 days are available; where coordinates and elevation of a station are; what a refusal looks like; time zone of the instants. What could not be found out is said.
- [x] **Step 5: Copy the scrubbed answers** to `tests/MeteoVda.Tests/Recorded/`, cut to a few days each, with the source and its CC BY 4.0 licence named in a `README.md` there. Search them for the token and cookie values. Expected: none found, and the Secret scan job passes.
- [x] **Step 6: Commit** `docs: how the source answers, with recorded answers`, open the pull request.

Then the plan for steps 3 to 6 of the spec is written from the notes.
