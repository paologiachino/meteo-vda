import { Component, computed, inject, input } from '@angular/core';
import { Router, RouterLink } from '@angular/router';

import { StationsStore } from '../../core/stations.store';
import { Choice } from '../../shared/choice';
import { ElevationMenu } from '../../shared/elevation-menu';
import { elevationSlices, isInSlice } from '../../shared/elevation-slice';
import { formatNumber, formatValue, formatWhen } from '../../shared/format';
import { stationPlace } from '../../shared/last-values';
import { StationsStatus } from '../../shared/stations-status';
import {
  formatChange,
  measuresSnow,
  readOrder,
  SNOW_ORDERS,
  SnowOrder,
  snowRows,
} from './snow-order';

/** The snow of all the stations that measure it, side by side. */
@Component({
  selector: 'app-snow-page',
  imports: [Choice, ElevationMenu, RouterLink, StationsStatus],
  templateUrl: './snow-page.html',
})
export class SnowPage {
  /** From the address. */
  readonly ordine = input<string>();
  readonly quota = input<string>();

  protected readonly store = inject(StationsStore);
  private readonly router = inject(Router);

  protected readonly orders = SNOW_ORDERS;
  protected readonly order = computed(() => readOrder(this.ordine()));
  /** Of the stations that measure the snow. */
  protected readonly slices = computed(() =>
    elevationSlices(
      (this.store.stations() ?? []).filter(measuresSnow).map(({ elevation }) => elevation),
    ),
  );
  /** All of them when the address asks for one without such stations. */
  protected readonly slice = computed(
    () => this.slices().find(({ from }) => String(from) === this.quota())?.from ?? null,
  );

  private readonly found = computed(() =>
    snowRows(
      (this.store.stations() ?? []).filter(({ elevation }) => isInSlice(elevation, this.slice())),
      this.order(),
      this.store.now(),
    ),
  );
  protected readonly rows = computed(() =>
    this.found().rows.map(({ station, depth, at, change24, change72, jump }) => ({
      id: station.id,
      name: station.name,
      place: stationPlace(station),
      depth: formatValue('snow_depth', depth),
      when: formatWhen(at, this.store.now()),
      change24: formatChange(change24),
      change72: formatChange(change72),
      jump: jump === null ? null : `Salti sospetti: ${formatNumber(jump, 0)} cm in un'ora`,
    })),
  );
  protected readonly without = computed(() => {
    const { without } = this.found();
    return without === 0
      ? null
      : without === 1
        ? '1 stazione che misura la neve non ha un valore recente.'
        : `${without} stazioni che misurano la neve non hanno un valore recente.`;
  });

  constructor() {
    this.store.load();
  }

  protected choose(order: SnowOrder, quota: number | null): void {
    void this.router.navigate([], {
      queryParams: {
        ordine: SNOW_ORDERS.find((o) => o.value === order)?.address || null,
        quota,
      },
      // "Back" leaves the page, not the last choice; and the page stays where it is
      replaceUrl: true,
      scroll: 'manual',
    });
  }
}
