CREATE TABLE hardware_readings (
    provider INTEGER NOT NULL, device TEXT NOT NULL, metric INTEGER NOT NULL, utc INTEGER NOT NULL,
    value REAL NOT NULL, seconds REAL NOT NULL, confidence INTEGER NOT NULL,
    PRIMARY KEY(provider, device, metric, utc)
) WITHOUT ROWID;
CREATE INDEX hardware_readings_time ON hardware_readings(utc);

CREATE TABLE hardware_state (
    provider INTEGER NOT NULL, device TEXT NOT NULL, metric INTEGER NOT NULL,
    value TEXT NOT NULL, utc INTEGER NOT NULL,
    PRIMARY KEY(provider, device, metric)
) WITHOUT ROWID;

CREATE TABLE hardware_events (
    id INTEGER PRIMARY KEY,
    utc INTEGER NOT NULL, provider INTEGER NOT NULL, kind INTEGER NOT NULL,
    metric INTEGER, device TEXT NOT NULL, before_value TEXT, after_value TEXT
);
CREATE INDEX hardware_events_time ON hardware_events(utc DESC, id DESC);

CREATE TABLE hardware_rollups (
    provider INTEGER NOT NULL, device TEXT NOT NULL, metric INTEGER NOT NULL, utc INTEGER NOT NULL,
    width_ms INTEGER NOT NULL, sum_value REAL NOT NULL, weighted_value REAL NOT NULL, seconds REAL NOT NULL,
    minimum REAL NOT NULL, maximum REAL NOT NULL, count INTEGER NOT NULL, confidence INTEGER NOT NULL,
    PRIMARY KEY(provider, device, metric, width_ms, utc)
) WITHOUT ROWID;
CREATE INDEX hardware_rollups_time ON hardware_rollups(width_ms, utc);
