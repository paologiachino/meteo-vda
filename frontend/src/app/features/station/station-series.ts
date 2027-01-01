import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { forkJoin, map, Observable, Subscription } from 'rxjs';

import { MeteoApi } from '../../core/meteo-api';
import { DayValue, HourValue, Parameter } from '../../core/meteo-api.types';
import { Period, range, Range } from './period';

/** What was measured in a period, by hour or by day. The instants are in milliseconds. */
export type Points =
  | { step: 'hour'; points: { x: number; value: number }[] }
  | { step: 'day'; points: ({ x: number } & Omit<DayValue, 'date'>)[] };

export interface StationData extends Range {
  station: number;
  period: Period;
  series: Partial<Record<Parameter, Points>>;
}

/** The series of the station's page: only the last question counts. */
@Injectable()
export class StationSeries {
  private readonly api = inject(MeteoApi);
  private asking?: Subscription;

  /** Kept while another period is asked. */
  readonly data = signal<StationData | null>(null);
  readonly loading = signal(false);
  readonly failed = signal(false);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.asking?.unsubscribe());
  }

  load(station: number, parameters: readonly Parameter[], period: Period): void {
    this.asking?.unsubscribe();
    if (this.data()?.station !== station) {
      this.data.set(null);
    }
    this.loading.set(true);
    this.failed.set(false);
    const asked = range(period, new Date());
    const series: Partial<Record<Parameter, Observable<Points>>> = {};
    for (const parameter of parameters) {
      if (asked.step === 'hour') {
        series[parameter] = this.api
          .hours(station, parameter, asked.from, asked.to)
          .pipe(map(({ values }) => ({ step: 'hour', points: values.map(ofHour) })));
      } else if (parameter !== 'wind_direction') {
        // The mean of directions means nothing: by day there is none
        series[parameter] = this.api
          .days(station, parameter, asked.from, asked.to)
          .pipe(map(({ values }) => ({ step: 'day', points: values.map(ofDay) })));
      }
    }
    this.asking = forkJoin(series as Record<string, Observable<Points>>).subscribe({
      next: (answers) => this.data.set({ ...asked, station, period, series: answers }),
      error: () => {
        this.failed.set(true);
        this.loading.set(false);
      },
      complete: () => this.loading.set(false),
    });
  }
}

const ofHour = ({ at, value }: HourValue) => ({ x: Date.parse(at), value });
const ofDay = ({ date, ...values }: DayValue) => ({ x: Date.parse(date), ...values });
