CREATE TABLE benchmark_runs (
    id TEXT PRIMARY KEY NOT NULL,
    started_utc INTEGER NOT NULL,
    state INTEGER NOT NULL,
    data_json TEXT NOT NULL
);
CREATE INDEX benchmarks_time ON benchmark_runs(started_utc DESC,id);
CREATE TABLE benchmark_frames (
    benchmark_id TEXT NOT NULL REFERENCES benchmark_runs(id) ON DELETE CASCADE,
    utc_ticks INTEGER NOT NULL,
    milliseconds REAL NOT NULL,
    PRIMARY KEY (benchmark_id,utc_ticks)
) WITHOUT ROWID;
