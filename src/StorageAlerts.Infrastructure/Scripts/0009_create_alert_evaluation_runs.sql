-- 0009: one row per rule-engine run (after a weather fetch, manual, or after a simulated reading).
-- The counters answer "what did this run change?" for monitoring and the demo.

CREATE TABLE alert_evaluation_runs (
    id                 BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    trigger_type       ENUM('AfterFetch','Manual','Simulation') NOT NULL,
    fetch_run_id       BIGINT UNSIGNED NULL,               -- the weather run that caused it (if any)
    started_at_utc     DATETIME(6)   NOT NULL,
    finished_at_utc    DATETIME(6)   NULL,
    status             ENUM('Running','Succeeded','Failed','Skipped') NOT NULL,
    rooms_evaluated    INT           NOT NULL DEFAULT 0,
    alerts_raised      INT           NOT NULL DEFAULT 0,
    alerts_escalated   INT           NOT NULL DEFAULT 0,
    alerts_repeated    INT           NOT NULL DEFAULT 0,
    alerts_resolved    INT           NOT NULL DEFAULT 0,
    error_summary      VARCHAR(1000) NULL,
    PRIMARY KEY (id),
    INDEX ix_alert_evaluation_runs_started (started_at_utc),
    INDEX ix_alert_evaluation_runs_fetch (fetch_run_id),
    CONSTRAINT fk_alert_evaluation_runs_fetch
        FOREIGN KEY (fetch_run_id) REFERENCES weather_fetch_runs (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
