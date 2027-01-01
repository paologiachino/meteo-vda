-- The thresholds of the events, each time they were changed: rows are only added,
-- the last is in use. Without any, the initial ones of EventThresholds.
CREATE TABLE event_thresholds (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    saved_at timestamptz NOT NULL,
    thresholds jsonb NOT NULL         -- by name
);

-- The natural events found in the measurements. Each calculation replaces them all,
-- so an id means nothing outside these two tables.
CREATE TABLE events (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    type text NOT NULL CHECK (type IN ('snowfall', 'intense_rain', 'prolonged_rain', 'heat', 'foehn')),
    started_at timestamptz NOT NULL,
    ended_at timestamptz NOT NULL,    -- the last hour; of the heat, the midnight after the last day
    band text CHECK (band IN ('low', 'middle', 'high')),
    confirmed boolean NOT NULL,
    with_foehn boolean NOT NULL
);

CREATE TABLE event_stations (
    event_id bigint NOT NULL REFERENCES events ON DELETE CASCADE,
    station_id int NOT NULL REFERENCES stations,
    started_at timestamptz NOT NULL,
    ended_at timestamptz NOT NULL,
    may_be_snow boolean NOT NULL,
    amounts jsonb NOT NULL,           -- name, unit, value and hour of each
    PRIMARY KEY (event_id, station_id, started_at)
);

-- The last calculation: one row, or none before the first.
CREATE TABLE event_calculations (
    only_one boolean PRIMARY KEY DEFAULT true CHECK (only_one),
    calculated_at timestamptz NOT NULL,
    rules_version int NOT NULL,       -- of the rules in the code
    measured_since timestamptz        -- the first hour of the archive
);
