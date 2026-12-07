CREATE TABLE devices (
    id INTEGER PRIMARY KEY CHECK (id = 1),
    first_seen_utc INTEGER NOT NULL
);
CREATE TABLE batteries (
    id TEXT PRIMARY KEY,
    device_id INTEGER NOT NULL REFERENCES devices(id),
    manufacturer TEXT, model TEXT, chemistry TEXT,
    first_seen_utc INTEGER NOT NULL, last_seen_utc INTEGER NOT NULL
);
CREATE TABLE samples (
    id INTEGER PRIMARY KEY,
    device_id INTEGER NOT NULL REFERENCES devices(id),
    utc INTEGER NOT NULL,
    power_source INTEGER NOT NULL,
    presence INTEGER NOT NULL,
    source INTEGER NOT NULL,
    total_json TEXT NOT NULL,
    unavailable_interfaces INTEGER NOT NULL,
    system_remaining_seconds REAL
);
CREATE INDEX samples_by_time ON samples(utc, id);
CREATE TABLE battery_samples (
    sample_id INTEGER NOT NULL REFERENCES samples(id) ON DELETE CASCADE,
    battery_id TEXT NOT NULL REFERENCES batteries(id),
    source INTEGER NOT NULL, quality INTEGER NOT NULL, relative INTEGER NOT NULL,
    percent REAL, remaining_wh REAL, full_wh REAL, design_wh REAL, power_w REAL,
    voltage_v REAL, cycles INTEGER, temperature_c REAL, charge INTEGER NOT NULL, driver_seconds REAL,
    PRIMARY KEY (sample_id, battery_id)
);
CREATE INDEX battery_samples_by_battery ON battery_samples(battery_id, sample_id);
CREATE TABLE battery_health (
    battery_id TEXT NOT NULL REFERENCES batteries(id),
    sample_id INTEGER NOT NULL REFERENCES samples(id) ON DELETE CASCADE,
    utc INTEGER NOT NULL, full_wh REAL, design_wh REAL, cycle_count INTEGER,
    health_percent REAL, source INTEGER NOT NULL,
    PRIMARY KEY(battery_id, sample_id)
);
CREATE INDEX health_by_time ON battery_health(utc);
CREATE TABLE recorder_state (
    id INTEGER PRIMARY KEY CHECK (id = 1),
    checkpoint_json TEXT,
    heartbeat_utc INTEGER NOT NULL
);
CREATE TABLE system_events (
    id INTEGER PRIMARY KEY,
    device_id INTEGER NOT NULL REFERENCES devices(id),
    utc INTEGER NOT NULL,
    kind TEXT NOT NULL
);
CREATE INDEX events_by_time ON system_events(utc);
CREATE TABLE measurement_gaps (
    id INTEGER PRIMARY KEY,
    device_id INTEGER NOT NULL REFERENCES devices(id),
    start_utc INTEGER NOT NULL, end_utc INTEGER NOT NULL,
    duration_seconds REAL NOT NULL, reason TEXT NOT NULL
);
CREATE INDEX gaps_by_time ON measurement_gaps(start_utc);
CREATE TABLE settings (
    key TEXT PRIMARY KEY, value_json TEXT NOT NULL
);
