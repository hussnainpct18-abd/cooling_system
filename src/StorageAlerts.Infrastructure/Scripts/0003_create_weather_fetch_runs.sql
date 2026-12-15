-- 0003: one row per weather ingestion run (scheduled by the Worker, or manual via the API).
-- Used for monitoring ("did the 3 am run work?") and audit ("which run produced this reading?").

CREATE TABLE weather_fetch_runs (
    id                   BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    trigger_type         ENUM('Scheduled','Manual') NOT NULL,
    started_at_utc       DATETIME(6)   NOT NULL,
    finished_at_utc      DATETIME(6)   NULL,
    status               ENUM('Running','Succeeded','PartialFailure','Failed','Skipped') NOT NULL,
    locations_total      INT           NOT NULL DEFAULT 0,
    locations_succeeded  INT           NOT NULL DEFAULT 0,
    locations_failed     INT           NOT NULL DEFAULT 0,
    readings_stored      INT           NOT NULL DEFAULT 0,
    error_summary        VARCHAR(1000) NULL,
    PRIMARY KEY (id),
    INDEX ix_weather_fetch_runs_started (started_at_utc)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
