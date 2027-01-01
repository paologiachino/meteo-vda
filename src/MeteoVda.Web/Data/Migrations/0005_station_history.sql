-- The years before the first read, asked a few stations at a time.
ALTER TABLE stations
    ADD COLUMN history_from timestamptz,                -- the first instant asked; null: not yet
    ADD COLUMN history_found boolean,                   -- whether something was there, in any of those years
    ADD COLUMN history_failures int NOT NULL DEFAULT 0; -- questions without a good answer, in a row
