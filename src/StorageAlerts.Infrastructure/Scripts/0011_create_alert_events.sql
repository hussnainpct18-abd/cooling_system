-- 0011: the history of every alert (the timeline). APPEND-ONLY, like weather_readings.
-- Acknowledgements are events too (type 'Acknowledged', with the user and the note).
-- user_id NULL = done by the system (rule engine).

CREATE TABLE alert_events (
    id                  BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    alert_id            BIGINT UNSIGNED NOT NULL,
    event_type          ENUM('Raised','Escalated','Acknowledged','Resolved') NOT NULL,
    at_utc              DATETIME(6)     NOT NULL,
    user_id             INT UNSIGNED    NULL,
    from_severity       ENUM('Warning','Critical') NULL,   -- Escalated only
    to_severity         ENUM('Warning','Critical') NULL,   -- Raised / Escalated
    note                VARCHAR(500)    NULL,
    evaluation_run_id   BIGINT UNSIGNED NULL,              -- set when the rule engine wrote it
    PRIMARY KEY (id),
    INDEX ix_alert_events_alert (alert_id, at_utc),
    CONSTRAINT fk_alert_events_alert FOREIGN KEY (alert_id) REFERENCES alerts (id),
    CONSTRAINT fk_alert_events_user FOREIGN KEY (user_id) REFERENCES users (id),
    CONSTRAINT fk_alert_events_run FOREIGN KEY (evaluation_run_id) REFERENCES alert_evaluation_runs (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
