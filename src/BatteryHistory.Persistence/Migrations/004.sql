CREATE TABLE session_annotations (
    session_id TEXT PRIMARY KEY NOT NULL REFERENCES energy_sessions(id) ON DELETE CASCADE,
    note TEXT NOT NULL CHECK(length(note) <= 4000),
    tags TEXT NOT NULL CHECK(length(tags) <= 250)
);
CREATE INDEX energy_sessions_by_charge_time ON energy_sessions(charge, start_utc, id);
