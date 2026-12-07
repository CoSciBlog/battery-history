CREATE TABLE tracked_applications (
    id INTEGER PRIMARY KEY,
    owner TEXT NOT NULL,
    executable TEXT NOT NULL COLLATE NOCASE,
    category INTEGER NOT NULL,
    custom_category TEXT,
    manual INTEGER NOT NULL DEFAULT 0,
    UNIQUE(owner, executable)
);
CREATE TABLE tracked_processes (
    id INTEGER PRIMARY KEY,
    application_id INTEGER NOT NULL REFERENCES tracked_applications(id) ON DELETE CASCADE,
    boot TEXT NOT NULL,
    windows_session INTEGER NOT NULL,
    pid INTEGER NOT NULL,
    started_utc INTEGER NOT NULL,
    executable TEXT NOT NULL,
    last_utc INTEGER NOT NULL,
    ended_utc INTEGER,
    UNIQUE(application_id, boot, windows_session, pid, started_utc)
);
CREATE INDEX tracked_processes_app ON tracked_processes(application_id, last_utc);
CREATE TABLE application_resources (
    process_id INTEGER NOT NULL REFERENCES tracked_processes(id) ON DELETE CASCADE,
    utc INTEGER NOT NULL,
    seconds REAL NOT NULL, foreground REAL NOT NULL,
    cpu REAL, gpu REAL, ram_mib REAL, vram_mib REAL, read_kib REAL, written_kib REAL,
    PRIMARY KEY(process_id,utc)
) WITHOUT ROWID;
CREATE INDEX application_resources_by_time ON application_resources(utc);
