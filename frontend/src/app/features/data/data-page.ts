import { Component, computed, DestroyRef, effect, inject, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';

import { CollectionStore } from '../../core/collection.store';
import { MeteoApi } from '../../core/meteo-api';
import { ArchiveContents, MeasuredParameter } from '../../core/meteo-api.types';
import { CollectionStatus } from '../../shared/collection-status';
import { formatBytes, formatDay, formatNumber, formatWhen } from '../../shared/format';
import { PARAMETER_NAMES } from '../../shared/parameters';

const HOUR_MS = 3_600_000;

/** What the archive holds, when it is read, and the way to the thresholds. */
@Component({
  selector: 'app-data-page',
  imports: [CollectionStatus, RouterLink],
  templateUrl: './data-page.html',
})
export class DataPage {
  protected readonly collection = inject(CollectionStore);
  private readonly api = inject(MeteoApi);
  private asking?: Subscription;

  /** Null until the first answer; kept while another is asked. */
  private readonly contents = signal<ArchiveContents | null>(null);
  protected readonly failed = signal(false);

  private readonly running = computed(() => this.collection.state()?.running ?? false);
  protected readonly lastRead = computed(() => {
    const at = this.collection.state()?.last_read_at;
    return at ? formatWhen(at, this.collection.now()) : null;
  });
  protected readonly shown = computed(() => {
    const [contents, now] = [this.contents(), this.collection.now()];
    if (!contents) {
      return null;
    }
    const { calculated_at, measured_since, stations, measurements, parameters, size } = contents;
    const years = yearsOf(parameters);
    const mostStations = Math.max(1, ...parameters.flatMap((p) => p.years.map((y) => y.stations)));
    return {
      calculated: formatWhen(calculated_at, now),
      since: measured_since && formatDay(new Date(measured_since), now),
      stations: formatNumber(stations.active, 0),
      measured: formatNumber(stations.measured, 0),
      measurements: formatNumber(measurements, 0),
      years,
      parameters: parameters.map((parameter) => ({
        name: PARAMETER_NAMES[parameter.name],
        stations: formatNumber(parameter.stations, 0),
        first: parameter.first_measured_at
          ? formatDay(new Date(parameter.first_measured_at), now)
          : '-',
        last: parameter.last_measured_at ? formatWhen(parameter.last_measured_at, now) : '-',
        measurements: formatNumber(parameter.measurements, 0),
        years: years.map((year) => {
          const of = parameter.years.find((y) => y.year === year);
          if (!of) {
            return { year, stations: 0, width: 0, hours: 0, share: '' };
          }
          const hours = of.stations * hoursOf(year, new Date(calculated_at));
          const share = Math.min(100, (of.measurements / hours) * 100);
          return {
            year,
            stations: of.stations,
            width: (of.stations / mostStations) * 100,
            hours: share,
            share: share < 1 ? '<1%' : `${Math.round(share)}%`,
          };
        }),
      })),
      size: {
        all: formatBytes(size.database_bytes),
        measurements: formatBytes(size.measurements_bytes),
        events: formatBytes(size.events_bytes),
        rest: formatBytes(
          Math.max(0, size.database_bytes - size.measurements_bytes - size.events_bytes),
        ),
        growth:
          size.growth_bytes_per_year === null ? null : formatBytes(size.growth_bytes_per_year),
      },
    };
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => this.asking?.unsubscribe());
    // Now, and each time a reading ends: the counts are done again then
    effect(() => {
      if (!this.running()) {
        untracked(() => this.load());
      }
    });
  }

  protected load(): void {
    this.asking?.unsubscribe();
    this.failed.set(false);
    this.asking = this.api.archive().subscribe({
      next: (contents) => this.contents.set(contents),
      error: () => this.failed.set(true),
    });
  }
}

/** From the first to the last, also those without anything. */
function yearsOf(parameters: readonly MeasuredParameter[]): number[] {
  const measured = parameters.flatMap(({ years }) => years.map(({ year }) => year));
  if (measured.length === 0) {
    return [];
  }
  const first = Math.min(...measured);
  return Array.from({ length: Math.max(...measured) - first + 1 }, (_, i) => first + i);
}

/** Those of a year, until now in the one that goes on. */
function hoursOf(year: number, now: Date): number {
  const end = Math.min(Date.UTC(year + 1, 0), now.getTime());
  return Math.max(1, (end - Date.UTC(year, 0)) / HOUR_MS);
}
