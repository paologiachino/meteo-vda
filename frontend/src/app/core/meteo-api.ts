import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';

import {
  ArchiveContents,
  CollectionState,
  DayValue,
  EventsAnswer,
  Health,
  HourValue,
  LatestConditions,
  Parameter,
  Reading,
  Series,
  StationInfo,
  Thresholds,
  ThresholdsSaved,
  Webcam,
} from './meteo-api.types';

const API = '/api/v1';

/** The service's public API, the only source of data of the site. */
@Injectable({ providedIn: 'root' })
export class MeteoApi {
  private readonly http = inject(HttpClient);

  health(): Observable<Health> {
    return this.http.get<Health>(`${API}/health`);
  }

  stations(): Observable<StationInfo[]> {
    return this.http
      .get<{ stations: StationInfo[] }>(`${API}/stations`)
      .pipe(map((answer) => answer.stations));
  }

  latest(): Observable<LatestConditions[]> {
    return this.http
      .get<{ stations: LatestConditions[] }>(`${API}/stations/latest`)
      .pipe(map((answer) => answer.stations));
  }

  hours(id: number, parameter: Parameter, from: Date, to: Date): Observable<Series<HourValue>> {
    return this.series(id, parameter, from, to, 'hour');
  }

  /** Not for the wind direction, whose mean means nothing. */
  days(
    id: number,
    parameter: Exclude<Parameter, 'wind_direction'>,
    from: Date,
    to: Date,
  ): Observable<Series<DayValue>> {
    return this.series(id, parameter, from, to, 'day');
  }

  /** The natural events that touch the period, at most 366 days long. */
  events(from: Date, to: Date): Observable<EventsAnswer> {
    return this.http.get<EventsAnswer>(`${API}/events`, {
      params: { from: from.toISOString(), to: to.toISOString() },
    });
  }

  thresholds(): Observable<Thresholds> {
    return this.http.get<Thresholds>(`${API}/events/thresholds`);
  }

  /** Saves all of them and has the events found again, which takes some seconds. */
  saveThresholds(
    basedOn: number | null,
    values: Record<string, number>,
  ): Observable<ThresholdsSaved> {
    return this.http.put<ThresholdsSaved>(`${API}/events/thresholds`, {
      based_on: basedOn,
      values,
    });
  }

  /** Has the service read the station from the source now. Only when a person asks for it. */
  read(id: number): Observable<Reading> {
    return this.http.post<Reading>(`${API}/stations/${id}/read`, null);
  }

  /** What the archive holds. After a restart of the service it can take some seconds. */
  archive(): Observable<ArchiveContents> {
    return this.http.get<ArchiveContents>(`${API}/archive`);
  }

  /** When all the stations are read. */
  collection(): Observable<CollectionState> {
    return this.http.get<CollectionState>(`${API}/collection`);
  }

  /** Has the service read all the stations from the source now. Only when a person asks for it. */
  startCollection(): Observable<CollectionState> {
    // As JSON, which the service wants
    return this.http.post<CollectionState>(`${API}/collection`, {});
  }

  /** Where the webcams are; their photos are loaded from their sources. */
  webcams(): Observable<Webcam[]> {
    return this.http
      .get<{ webcams: Webcam[] }>(`${API}/webcams`)
      .pipe(map((answer) => answer.webcams));
  }

  private series<T>(id: number, parameter: Parameter, from: Date, to: Date, step: 'hour' | 'day') {
    return this.http.get<Series<T>>(`${API}/stations/${id}/series`, {
      params: { parameter, from: from.toISOString(), to: to.toISOString(), step },
    });
  }
}
