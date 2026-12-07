CREATE TABLE battery_health_independent (
    battery_id TEXT NOT NULL REFERENCES batteries(id),
    sample_id INTEGER NOT NULL,
    utc INTEGER NOT NULL, full_wh REAL, design_wh REAL, cycle_count INTEGER,
    health_percent REAL, source INTEGER NOT NULL,
    PRIMARY KEY(battery_id, sample_id, utc)
);
INSERT INTO battery_health_independent SELECT * FROM battery_health;
DROP TABLE battery_health;
ALTER TABLE battery_health_independent RENAME TO battery_health;
CREATE INDEX health_by_time ON battery_health(utc);

CREATE TABLE battery_rollups (
    device TEXT NOT NULL, metric INTEGER NOT NULL, utc INTEGER NOT NULL, width_ms INTEGER NOT NULL,
    sum_value REAL NOT NULL, weighted_value REAL NOT NULL, seconds REAL NOT NULL,
    minimum REAL NOT NULL, maximum REAL NOT NULL, count INTEGER NOT NULL, quality INTEGER NOT NULL,
    PRIMARY KEY(device,metric,width_ms,utc)
) WITHOUT ROWID;
CREATE INDEX battery_rollups_time ON battery_rollups(width_ms,utc);

CREATE TABLE application_rollups (
    application_id INTEGER NOT NULL REFERENCES tracked_applications(id) ON DELETE CASCADE,
    utc INTEGER NOT NULL, width_ms INTEGER NOT NULL,
    seconds REAL NOT NULL, foreground REAL NOT NULL,
    cpu_weighted REAL, cpu_seconds REAL NOT NULL, cpu_peak REAL,
    gpu_weighted REAL, gpu_seconds REAL NOT NULL, gpu_peak REAL,
    ram REAL, vram REAL, read_kib REAL, written_kib REAL, count INTEGER NOT NULL,
    PRIMARY KEY(application_id,width_ms,utc)
) WITHOUT ROWID;
CREATE INDEX application_rollups_time ON application_rollups(width_ms,utc);
CREATE INDEX hardware_event_state ON hardware_events(provider,metric,device,utc DESC);
