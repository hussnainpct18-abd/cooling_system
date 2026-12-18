-- 0010: alerts. ONE open alert per room + condition family (deduplication):
--   * the same problem again    -> occurrence_count + 1 on the SAME row ("Seen x7"), no new row
--   * Warning becomes Critical  -> the SAME row is escalated (an event records it)
--   * N clear checks in a row   -> resolved by the system
-- open_key is a generated column that is NULL once the alert is resolved. A UNIQUE index allows any
-- number of NULLs, so MySQL itself refuses a second OPEN alert for the same room + family.
-- snapshot_json keeps the limits, formula and values AT THE TIME it was raised (audit): later rule
-- or room changes do not change it. first/latest_reading_id point at the exact append-only readings.

CREATE TABLE alerts (
    id                           BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    room_id                      INT UNSIGNED    NOT NULL,
    family                       ENUM('Heat','Cold','Humidity','StaleData','RequirementConflict') NOT NULL,
    severity                     ENUM('Warning','Critical') NOT NULL,
    state                        ENUM('Open','Acknowledged','Resolved') NOT NULL,
    rule_code                    VARCHAR(50)     NOT NULL,
    summary                      VARCHAR(300)    NOT NULL,   -- short explanation for lists
    raised_at_utc                DATETIME(6)     NOT NULL,
    last_seen_at_utc             DATETIME(6)     NOT NULL,
    updated_at_utc               DATETIME(6)     NOT NULL,   -- every change; used by ?changedSinceUtc
    occurrence_count             INT             NOT NULL DEFAULT 1,
    consecutive_clear_checks     INT             NOT NULL DEFAULT 0,
    forecast_only                BOOLEAN         NOT NULL,   -- true while only forecasts triggered it
    expected_at_utc              DATETIME(6)     NULL,       -- forecast alerts: the hour it is expected
    first_reading_id             BIGINT UNSIGNED NULL,       -- NULL for StaleData (no reading)
    latest_reading_id            BIGINT UNSIGNED NULL,
    snapshot_json                JSON            NOT NULL,
    raised_by_evaluation_run_id  BIGINT UNSIGNED NOT NULL,
    resolved_at_utc              DATETIME(6)     NULL,
    resolved_by_user_id          INT UNSIGNED    NULL,       -- NULL + resolved = resolved by the system
    resolution_reason            ENUM('Manual','ConditionCleared','ForecastDidNotOccur') NULL,
    row_version                  INT             NOT NULL DEFAULT 1, -- +1 on every change (409 check)
    open_key                     VARCHAR(40) AS
        (CASE WHEN state <> 'Resolved' THEN CONCAT(room_id, ':', family) END) STORED,
    PRIMARY KEY (id),
    CONSTRAINT uq_alerts_open_key UNIQUE (open_key),
    INDEX ix_alerts_updated (updated_at_utc),
    INDEX ix_alerts_state_raised (state, raised_at_utc),
    INDEX ix_alerts_room (room_id),
    CONSTRAINT fk_alerts_room FOREIGN KEY (room_id) REFERENCES rooms (id),
    CONSTRAINT fk_alerts_first_reading FOREIGN KEY (first_reading_id) REFERENCES weather_readings (id),
    CONSTRAINT fk_alerts_latest_reading FOREIGN KEY (latest_reading_id) REFERENCES weather_readings (id),
    CONSTRAINT fk_alerts_evaluation_run FOREIGN KEY (raised_by_evaluation_run_id) REFERENCES alert_evaluation_runs (id),
    CONSTRAINT fk_alerts_resolved_by FOREIGN KEY (resolved_by_user_id) REFERENCES users (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
