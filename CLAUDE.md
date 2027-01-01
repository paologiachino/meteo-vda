# CLAUDE.md — meteo-vda

Working rules for Claude Code in this repository. The owner is Paolo, who validates every change and also uses the project to learn: explain non-obvious choices and proceed in small steps.

## Project

A .NET service that keeps the measurements of the Valle d'Aosta weather stations and gives them through an API, first of all to Zonedose, and a website on the same API (`frontend/`, served by the service). Design and plans are in `docs/superpowers/`; those of 2026-11-22 (Python) are kept for their history only.

## Working method

- Always work on a branch (`feature/...`, `fix/...`, `chore/...`, `docs/...`); pull requests go to `main`. Paolo merges them.
- Small steps, each with its tests. Do not call a piece of work finished without running `docker compose run --rm tests`; if you cannot, say so. For the website, in `frontend/`: `npm run lint`, `npm run format:check`, `npm test -- --watch=false`, `npm run build`.
- Chat with Paolo is in Italian. Code, comments, documentation, commits (`feat:`, `fix:`, `chore:`, `docs:`, `test:`) and pull requests are in English.

## Rules

- ASP.NET Core on .NET 10, without Orchard; PostgreSQL without PostGIS. Warnings are errors; versions only in `Directory.Packages.props`.
- Settings only from `METEO_VDA_*` environment variables; the thresholds of the events are data, changed in the page "Soglie". No secret in the repository.
- The API is under `/api/v1`, read-only (but `POST /stations/{id}/read`, which asks the source for one station within strict limits, `POST /collection`, which starts the collection of all of them, once an hour at most, and `PUT /events/thresholds`, which saves the thresholds of the events), JSON with `snake_case` names. Every endpoint has a request in `bruno/`; `BrunoCollectionTests` fails otherwise.
- Tables change only through a new numbered file in `src/MeteoVda.Web/Data/Migrations`, applied by the migrate step; a file already merged is never edited. The service runs with a role that cannot create tables.
- Tests never call the region's site. Requests to it go one at a time, with a pause; any request made by hand or by a script needs Paolo's explicit yes first.
- No session token, cookie or CSRF value of the source in the repository or in the logs.
- Website: Angular, TypeScript, Tailwind CSS, with the look and the versions of Zonedose; texts in Italian. Data only from the API. Tests never call it, nor the providers of the maps. No page asks for the reading of a station by itself.
- This repository is meant to be public, under the AGPL-3.0: nothing in it, commits and pull requests included, about where or how the owner runs it (hosts, domains, networks, other repositories of theirs).
- A deployment can build from its own copy of the `Dockerfile`: a pull request that changes it says so.
- The points a client asks about are neither stored nor logged.
- Times in UTC. Every value goes out with its time and its station.
