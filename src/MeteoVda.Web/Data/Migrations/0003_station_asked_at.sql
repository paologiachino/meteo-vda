-- The last time something was asked about the station, answered or not. After
-- read_until: the last question had no good answer, and the others come first.
ALTER TABLE stations ADD COLUMN asked_at timestamptz;
