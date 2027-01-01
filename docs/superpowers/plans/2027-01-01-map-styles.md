# Map Styles Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the five map styles of Zonedose under the stations, in a repository ready to be public.

**Architecture:** `map-styles.ts` and the menu are copied from Zonedose and cut to what is needed here.
The style of the map is always a base, whose names begin with `base:`, and the zones over it; a change of
base replaces the whole style, and what the zones show is applied again when it is ready.

**Tech Stack:** Angular, MapLibre, Vitest. No new package.

**Spec:** [docs/superpowers/specs/2027-01-01-map-styles-design.md](../specs/2027-01-01-map-styles-design.md)

## Global Constraints

- Texts of the website in Italian; code, comments and commits in English. Tests never call a map provider.
- Maptoolkit's logo, 24 px at least, and the credits are never covered, at any width.
- Nothing about where or how the owner runs the service, in files, commits or pull requests.

## Review Focus

1. The style kept in the browser cannot be had at the start: the standard map, and the notice. Task 2.
2. Two styles chosen quickly: only the last is drawn. Task 2.
3. "Zone" chosen while a style is on its way: no street map comes over the zones. Task 2, in a real browser.
4. A style that failed, chosen again: it is asked again. Task 2.
5. A popover near the lower edge: it does not cover the logo nor the credits. Task 3, at 375 px.

---

### Task 1: Ready to be public

**Files:** `LICENSE`, `README.md`, `CLAUDE.md`, `docker-compose.yml`, `Service.cs` (a comment), `docs/`.

- [x] No host, domain, network or other repository of the owner's in any file. Commit.

### Task 2: The styles

**Files:** create `shared/map/map-styles{,.spec}.ts`, `shared/map/map-style-menu{,.spec}.ts`, `public/images/maptoolkit.png`;
modify `shared/map/maplibre.ts` (without `baseSource`), `features/map/station-map{,.spec}.ts`, `styles.css`.

**Produces:** `MapStyleChoice.chosen: Signal<MapStyleId>` and `choose(id: string)`, kept as `meteo-vda.map-style`;
`baseStyle(id)`, `firstBase(id)`, `overBase(base, drawings)`, `styleSwitcher(map, start, drawings, changing)`;
`StationMapRenderer.render(element, style)`, `StationMapHandle.setStyle(id): Promise<boolean>`.

- [x] Tests: the choice; the credits; no request for the styles made of images; the names of the base; the
  lines 1, 2 and 4 of Review Focus; the logo with Maptoolkit's styles only; the menu, with Esc, and absent
  with the zones. Fail, implement, pass, commit.

### Task 3: Check

- [x] The checks of CLAUDE.md; each style in a browser, desktop and 375 px. Push.

### Task 4: Publish, by the owner

- [ ] After the merge, with the owner's yes: the files of `main` start the public repository, with a
  history of its own. Before the service is updated to a version with the styles.
