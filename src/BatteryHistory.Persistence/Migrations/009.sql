CREATE TABLE imported_reports (
    id TEXT NOT NULL PRIMARY KEY, fingerprint TEXT NOT NULL UNIQUE,
    imported_utc INTEGER NOT NULL, source TEXT NOT NULL, metadata_json TEXT NOT NULL
);
CREATE INDEX imported_reports_time ON imported_reports(imported_utc DESC);
CREATE TABLE imported_report_rows (
    report_id TEXT NOT NULL REFERENCES imported_reports(id) ON DELETE CASCADE,
    position INTEGER NOT NULL, row_json TEXT NOT NULL,
    PRIMARY KEY (report_id,position)
) WITHOUT ROWID;
