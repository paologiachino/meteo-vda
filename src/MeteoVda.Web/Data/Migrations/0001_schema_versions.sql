-- Which migrations were applied. The migrate step adds a row after each one.
CREATE TABLE schema_versions (
    version int PRIMARY KEY,
    name text NOT NULL,
    applied_at timestamptz NOT NULL
);
