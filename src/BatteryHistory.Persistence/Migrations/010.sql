CREATE TABLE sample_tally (
    id INTEGER PRIMARY KEY CHECK(id = 1),
    sample_count INTEGER NOT NULL CHECK(sample_count >= 0)
);
INSERT INTO sample_tally VALUES(1, (SELECT count(*) FROM samples));
CREATE TRIGGER count_sample_insert AFTER INSERT ON samples BEGIN
    UPDATE sample_tally SET sample_count=sample_count+1 WHERE id=1;
END;
CREATE TRIGGER count_sample_delete AFTER DELETE ON samples BEGIN
    UPDATE sample_tally SET sample_count=sample_count-1 WHERE id=1;
END;
CREATE INDEX benchmark_pending ON benchmark_runs(state, started_utc);
