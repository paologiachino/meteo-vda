/** The answers of /api/v1, as the service writes them. What was not measured is absent or null, never 0. */

export type Parameter =
  'temperature' | 'humidity' | 'snow_depth' | 'wind_speed' | 'wind_direction' | 'precipitation';

export interface Health {
  status: string;
  last_read_at: string | null;
}

/** When all the stations are read. */
export interface CollectionState {
  enabled: boolean;
  running: boolean;
  /** Null while running, or when it is off. */
  next_at: string | null;
  /** From when a person can have them read, which can be past; null when it is off. */
  can_start_at: string | null;
  last_read_at: string | null;
  /** Null: there was none, or it has not ended. */
  last_outcome: 'done' | 'partial' | 'refused' | 'failed' | null;
}

export interface StationInfo {
  id: number;
  name: string;
  network: string;
  municipality: string | null;
  latitude: number | null;
  longitude: number | null;
  elevation_m: number | null;
  parameters: { name: Parameter; unit: string; last_measured_at: string }[];
}

export interface LatestValue {
  name: Parameter;
  unit: string;
  value: number;
  at: string;
}

export interface LatestConditions {
  id: number;
  values: LatestValue[];
  precipitation_24_hours: { total: number; unit: string; hours: number } | null;
  snow_change_24_hours: number | null;
  snow_change_72_hours: number | null;
  /** The largest sudden change that is more likely the sensor than the snow; null without any. */
  snow_suspicious_jump_72_hours: number | null;
}

export interface HourValue {
  at: string;
  value: number;
}

/** A day of the place. Precipitation has the total, the others the rest. */
export interface DayValue {
  date: string;
  hours: number;
  min?: number;
  max?: number;
  mean?: number;
  total?: number;
}

export interface Series<T> {
  station_id: number;
  parameter: Parameter;
  unit: string;
  step: 'hour' | 'day';
  values: T[];
}

export type EventType = 'snowfall' | 'intense_rain' | 'prolonged_rain' | 'heat' | 'foehn';

export interface EventAmount {
  name:
    | 'snow_rise'
    /** All that is on the ground when the rise ends; missing in an event found before it was kept. */
    | 'snow_depth'
    | 'rain_total'
    | 'rain_1_hour'
    | 'rain_3_hours'
    | 'rain_24_hours'
    | 'rain_72_hours'
    /** How much the highest temperature was over the mean of the same days in the other years. */
    | 'above_normal'
    | 'highest_temperature'
    | 'temperature_rise'
    | 'lowest_humidity'
    | 'strongest_wind'
    | 'wind_direction';
  unit: string;
  value: number;
  /** The last hour it is about. */
  at: string;
}

/** What a station measured of an event. The same one can be there twice, for two moments. */
export interface EventStation {
  id: number;
  name: string;
  elevation_m: number | null;
  start: string;
  end: string;
  /** Of rain: nobody measured how cold it was. */
  may_be_snow: boolean;
  amounts: EventAmount[];
}

export interface NaturalEvent {
  type: EventType;
  start: string;
  /** The last hour; of heat, the midnight after the last day. */
  end: string;
  ongoing: boolean;
  /** False for a foehn seen by fewer stations than its threshold. */
  confirmed: boolean;
  with_foehn: boolean;
  stations: EventStation[];
}

export interface EventsAnswer {
  /** Null before the first calculation. */
  calculated_at: string | null;
  /** The first hour of the archive, null when it is empty. */
  measured_since: string | null;
  /** The latest first. */
  events: NaturalEvent[];
}

/** From when on something is an event. */
export interface ThresholdField {
  name: string;
  unit: string;
  value: number;
  initial: number;
  min: number;
  max: number;
  /** Only whole numbers. */
  whole: boolean;
}

export interface ThresholdChange {
  saved_at: string;
  name: string;
  from: number;
  to: number;
}

export interface Thresholds {
  /** Of the version; null while the initial values are in use. */
  id: number | null;
  saved_at: string | null;
  fields: ThresholdField[];
  /** The latest first. */
  changes: ThresholdChange[];
}

/** With the events of the last 365 days, before and after. */
export interface ThresholdsSaved {
  id: number | null;
  before: Record<EventType, number>;
  after: Record<EventType, number>;
}

export interface Reading {
  /** False when the station was read less than an hour ago, and the source was not asked. */
  read: boolean;
  read_at: string;
}

/** One type of value in the archive. */
export interface MeasuredParameter {
  name: Parameter;
  unit: string;
  stations: number;
  measurements: number;
  first_measured_at: string | null;
  last_measured_at: string | null;
  /** Only those with something, of the place. */
  years: { year: number; stations: number; measurements: number }[];
}

export interface ArchiveContents {
  calculated_at: string;
  measured_since: string | null;
  /** "measured": with measurements, also if they are not in the list any more. */
  stations: { active: number; measured: number };
  measurements: number;
  parameters: MeasuredParameter[];
  size: {
    database_bytes: number;
    measurements_bytes: number;
    events_bytes: number;
    /** An estimate; null with less than 30 days of measurements. */
    growth_bytes_per_year: number | null;
  };
}

/** A webcam of someone else. It has either the photo or the frame, and the other is null. */
export interface Webcam {
  id: string;
  name: string;
  /** Who publishes it, to be named beside the photo. */
  source: string;
  page_url: string;
  /** The last photo, always at the same address. */
  image_url: string | null;
  /** What its source offers to show it in another site. */
  embed_url: string | null;
  /** Null, with the longitude, when it is not known for sure. */
  latitude: number | null;
  longitude: number | null;
  elevation_m: number | null;
}
