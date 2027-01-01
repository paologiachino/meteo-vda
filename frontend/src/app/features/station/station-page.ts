import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';

import { StationsStore } from '../../core/stations.store';
import { Chart } from '../../shared/charts/chart';
import { Choice } from '../../shared/choice';
import { formatWhen } from '../../shared/format';
import { lastValues, stationPlace } from '../../shared/last-values';
import { StationsStatus } from '../../shared/stations-status';
import { Period, PERIODS, readPeriod } from './period';
import { CHARTED, seriesChart } from './series-chart';
import { StationRefresh } from './station-refresh';
import { StationSeries } from './station-series';

/** One station: what it measured last, and a chart of each quantity over a period. */
@Component({
  selector: 'app-station-page',
  imports: [Chart, Choice, RouterLink, StationRefresh, StationsStatus],
  providers: [StationSeries],
  templateUrl: './station-page.html',
})
export class StationPage {
  /** From the address. */
  readonly id = input.required<string>();
  readonly periodo = input<string>();

  protected readonly store = inject(StationsStore);
  protected readonly series = inject(StationSeries);
  private readonly router = inject(Router);

  protected readonly periods = PERIODS;
  protected readonly period = computed(() => readPeriod(this.periodo()));
  protected readonly station = computed(() =>
    this.store.stations()?.find((station) => String(station.id) === this.id()),
  );
  protected readonly place = computed(() => stationPlace(this.station()!));
  protected readonly last = computed(() => lastValues(this.station()!, this.store.now()));
  /** For a station silent for more than a day: when it measured last. */
  protected readonly lastMeasured = computed(() => {
    const times = this.station()!.parameters.map(({ at }) => at);
    return times.length === 0
      ? null
      : formatWhen(
          times.reduce((a, b) => (Date.parse(a) > Date.parse(b) ? a : b)),
          this.store.now(),
        );
  });
  protected readonly charts = computed(() => {
    const data = this.series.data();
    return data === null
      ? []
      : CHARTED.filter((parameter) => data.series[parameter]).map((p) => seriesChart(p, data));
  });

  private readonly version = signal(0);
  /** What the charts need: asked again only when it changes, as when there are new measures. */
  private readonly question = computed(
    () => {
      const station = this.station();
      return station
        ? {
            id: station.id,
            parameters: station.parameters.map(({ name }) => name),
            measured: station.parameters.map(({ at }) => at),
            period: this.period(),
            version: this.version(),
          }
        : null;
    },
    { equal: (a, b) => JSON.stringify(a) === JSON.stringify(b) },
  );

  constructor() {
    this.store.load();
    effect(() => {
      const question = this.question();
      if (question) {
        untracked(() => this.series.load(question.id, question.parameters, question.period));
      }
    });
    const title = inject(Title);
    effect(() => {
      const station = this.station();
      if (station) {
        title.setTitle(`${station.name} · Meteo VdA`);
      }
    });
  }

  protected choose(period: Period): void {
    void this.router.navigate([], {
      queryParams: { periodo: PERIODS.find((p) => p.value === period)?.address || null },
      // "Back" leaves the page, not the last choice; and the page stays where it is
      replaceUrl: true,
      scroll: 'manual',
    });
  }

  /** From the archive again: after "Aggiorna", or after an answer that did not come. */
  protected reload(): void {
    this.store.load();
    this.version.update((version) => version + 1);
  }
}
