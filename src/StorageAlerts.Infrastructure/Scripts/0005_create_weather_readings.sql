-- 0005: every weather value we downloaded. APPEND-ONLY: a newer forecast for the same hour is a
-- NEW row, never an UPDATE, so a future alert can point at the exact numbers that caused it.
--   valid_at_utc   = the hour/time the weather applies to
--   fetched_at_utc = when we downloaded it (lets us compare "forecast made 2 days ago" vs "today")

CREATE TABLE weather_readings (
    id              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    location_id     INT UNSIGNED    NOT NULL,
    fetch_run_id    BIGINT UNSIGNED NOT NULL,
    reading_type    ENUM('Observation','Forecast') NOT NULL,
    valid_at_utc    DATETIME(6)     NOT NULL,
    fetched_at_utc  DATETIME(6)     NOT NULL,
    temperature_c   DECIMAL(5,2)    NOT NULL,
    humidity_pct    DECIMAL(5,2)    NOT NULL,
    source          VARCHAR(50)     NOT NULL,           -- e.g. 'open-meteo'
    PRIMARY KEY (id),
    -- Same location + type + hour + download time = the same reading: INSERT IGNORE skips it.
    CONSTRAINT uq_weather_reading UNIQUE (location_id, reading_type, valid_at_utc, fetched_at_utc),
    INDEX ix_weather_lookup (location_id, reading_type, valid_at_utc),
    CONSTRAINT ck_weather_readings_humidity CHECK (humidity_pct BETWEEN 0 AND 100),
    CONSTRAINT fk_weather_readings_location
        FOREIGN KEY (location_id) REFERENCES locations (id),
    CONSTRAINT fk_weather_readings_run
        FOREIGN KEY (fetch_run_id) REFERENCES weather_fetch_runs (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
