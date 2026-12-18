-- 0007: cold storage rooms. Many rooms share one location (and so one outside weather).
-- The rule engine compares the city's weather with each room's own limits:
--   heat limit  = max_temp_c + cooling_capacity_c  (the hottest outside air the unit can still handle)
--   cold limit  = min_temp_c - Alerts:ColdToleranceC (configured, not stored here)
--   humidity    = max_humidity_pct
-- Products and per-product requirements come later (Part 3); until then the room's own limits apply.

CREATE TABLE rooms (
    id                  INT UNSIGNED  NOT NULL AUTO_INCREMENT,
    location_id         INT UNSIGNED  NOT NULL,
    code                VARCHAR(20)   NOT NULL,             -- short id shown everywhere, e.g. 'KHI-02'
    name                VARCHAR(100)  NOT NULL,             -- e.g. 'Frozen'
    min_temp_c          DECIMAL(5,2)  NOT NULL,             -- required inside range: minimum
    max_temp_c          DECIMAL(5,2)  NOT NULL,             -- required inside range: maximum
    max_humidity_pct    DECIMAL(5,2)  NOT NULL,
    cooling_capacity_c  DECIMAL(5,2)  NOT NULL,             -- how many degrees the unit can cool below outside air
    is_active           BOOLEAN       NOT NULL DEFAULT TRUE,
    created_at_utc      DATETIME(6)   NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    PRIMARY KEY (id),
    CONSTRAINT uq_rooms_code UNIQUE (code),
    INDEX ix_rooms_location (location_id),
    CONSTRAINT ck_rooms_temp_range CHECK (min_temp_c < max_temp_c),
    CONSTRAINT ck_rooms_humidity CHECK (max_humidity_pct BETWEEN 0 AND 100),
    CONSTRAINT ck_rooms_capacity CHECK (cooling_capacity_c >= 0),
    CONSTRAINT fk_rooms_location FOREIGN KEY (location_id) REFERENCES locations (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
