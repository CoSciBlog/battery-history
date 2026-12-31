-- Data migration. Match the last raw sample within one maximum sampling interval
-- and the first sample after boot, skipping the reconstructed startup phase.
SELECT off.data_json, previous.id, following.id
FROM energy_sessions off
JOIN energy_sessions startup ON startup.start_utc = off.end_utc
    AND startup.machine = 0 AND json_extract(startup.data_json, '$.BeginReason') = 9 -- BootChanged
JOIN samples previous ON previous.id = (
    SELECT id FROM samples WHERE utc BETWEEN off.start_utc - 300000 AND off.start_utc
    ORDER BY utc DESC, id DESC LIMIT 1
)
JOIN samples following ON following.utc = CASE
    WHEN startup.power = 0 AND json_extract(startup.data_json, '$.EndReason') = 0 -- Started
    THEN startup.end_utc ELSE startup.start_utc END
WHERE off.machine = 4 AND off.start_utc < off.end_utc
    AND json_array_length(off.data_json, '$.BatteryIds') = 0
    AND following.id = previous.id + 1;
