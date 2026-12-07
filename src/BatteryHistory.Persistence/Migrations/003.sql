CREATE TABLE system_sessions (
    id TEXT PRIMARY KEY,
    device_id INTEGER NOT NULL REFERENCES devices(id),
    start_utc INTEGER NOT NULL,
    end_utc INTEGER,
    data_json TEXT NOT NULL
);
CREATE INDEX system_sessions_by_time ON system_sessions(start_utc, end_utc);
CREATE TABLE energy_sessions (
    id TEXT PRIMARY KEY,
    system_id TEXT NOT NULL REFERENCES system_sessions(id),
    start_utc INTEGER NOT NULL,
    end_utc INTEGER,
    machine INTEGER NOT NULL, power INTEGER NOT NULL, charge INTEGER NOT NULL,
    data_json TEXT NOT NULL
);
CREATE INDEX energy_sessions_by_time ON energy_sessions(start_utc, end_utc);
CREATE INDEX energy_sessions_by_system ON energy_sessions(system_id, start_utc);
CREATE TABLE session_batteries (
    session_id TEXT NOT NULL REFERENCES energy_sessions(id) ON DELETE CASCADE,
    battery_id TEXT NOT NULL REFERENCES batteries(id),
    PRIMARY KEY(session_id, battery_id)
);
CREATE VIEW charging_sessions AS SELECT * FROM energy_sessions WHERE charge = 2;

-- Reserved for later providers, with no writes in the battery collector.
CREATE TABLE device_settings (
    device_id INTEGER NOT NULL REFERENCES devices(id),
    utc INTEGER NOT NULL, name TEXT NOT NULL, value_json TEXT,
    PRIMARY KEY(device_id, utc, name)
);
CREATE TABLE system_metrics (
    device_id INTEGER NOT NULL REFERENCES devices(id),
    utc INTEGER NOT NULL, name TEXT NOT NULL, value REAL, unit TEXT NOT NULL,
    PRIMARY KEY(device_id, utc, name)
);
CREATE TABLE applications (
    id INTEGER PRIMARY KEY,
    device_id INTEGER NOT NULL REFERENCES devices(id),
    local_identity TEXT NOT NULL,
    UNIQUE(device_id, local_identity)
);
CREATE TABLE application_samples (
    application_id INTEGER NOT NULL REFERENCES applications(id),
    utc INTEGER NOT NULL, metric TEXT NOT NULL, value REAL, unit TEXT NOT NULL,
    PRIMARY KEY(application_id, utc, metric)
);
CREATE TABLE hardware_sensors (
    id INTEGER PRIMARY KEY,
    device_id INTEGER NOT NULL REFERENCES devices(id),
    local_identity TEXT NOT NULL,
    unit TEXT NOT NULL,
    UNIQUE(device_id, local_identity)
);
CREATE TABLE sensor_samples (
    sensor_id INTEGER NOT NULL REFERENCES hardware_sensors(id),
    utc INTEGER NOT NULL, value REAL, quality INTEGER NOT NULL,
    PRIMARY KEY(sensor_id, utc)
);
CREATE TABLE aggregate_stats (
    device_id INTEGER NOT NULL REFERENCES devices(id),
    start_utc INTEGER NOT NULL, end_utc INTEGER NOT NULL, metric TEXT NOT NULL, value REAL, unit TEXT NOT NULL,
    PRIMARY KEY(device_id, start_utc, end_utc, metric)
);
