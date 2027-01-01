CREATE TABLE stations (
    id int PRIMARY KEY,               -- the source's number
    name text NOT NULL,
    network text NOT NULL,
    municipality text,
    elevation_m double precision,
    latitude double precision,
    longitude double precision,
    active boolean NOT NULL,          -- in the source's list, the last time it was read
    listed_at timestamptz NOT NULL,   -- the last time it was in the list
    details_read_at timestamptz,
    read_until timestamptz            -- up to when its values were read; null: never
);

CREATE TABLE measurements (
    station_id int NOT NULL REFERENCES stations,
    parameter smallint NOT NULL,      -- the source's number, enum Parameter
    measured_at timestamptz NOT NULL,
    value real NOT NULL,              -- a missing value has no row
    PRIMARY KEY (station_id, parameter, measured_at)
);

CREATE TABLE collector_runs (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    started_at timestamptz NOT NULL,
    ended_at timestamptz,             -- null: running, or interrupted
    outcome text CHECK (outcome IN ('done', 'partial', 'refused', 'failed')),
    stations_read int NOT NULL DEFAULT 0
);
