-- 0008: the demo tool (POST /api/demo/weather-readings) records its reading in a fetch run of type
-- 'Simulated', so every simulated reading still has a fetch_run_id, like real data.
-- (Old scripts are never edited; the ENUM is widened here.)

ALTER TABLE weather_fetch_runs
    MODIFY trigger_type ENUM('Scheduled','Manual','Simulated') NOT NULL;
