-- 0004: one row per location per run. Shows exactly which city failed, why, and how long it took.

CREATE TABLE weather_fetch_attempts (
    id               BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    run_id           BIGINT UNSIGNED NOT NULL,
    location_id      INT UNSIGNED    NOT NULL,          -- same type as locations.id (FK rule)
    succeeded        BOOLEAN         NOT NULL,
    http_status      INT             NULL,              -- filled when the provider reported one
    duration_ms      INT             NOT NULL,
    readings_stored  INT             NOT NULL DEFAULT 0,
    error_message    VARCHAR(1000)   NULL,
    created_at_utc   DATETIME(6)     NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    PRIMARY KEY (id),
    INDEX ix_weather_fetch_attempts_location (location_id, created_at_utc),
    CONSTRAINT fk_weather_fetch_attempts_run
        FOREIGN KEY (run_id) REFERENCES weather_fetch_runs (id),
    CONSTRAINT fk_weather_fetch_attempts_location
        FOREIGN KEY (location_id) REFERENCES locations (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
