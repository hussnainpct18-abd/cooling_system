-- 0001: locations = the cities/sites where cold storage rooms exist.
-- Weather is fetched per location, so latitude/longitude/time_zone live here.
-- All times are UTC (DATETIME has no time zone, so we fix the convention instead).

CREATE TABLE locations (
    id              INT UNSIGNED  NOT NULL AUTO_INCREMENT,
    name            VARCHAR(100)  NOT NULL,
    country_code    CHAR(2)       NOT NULL,
    latitude        DECIMAL(9,6)  NOT NULL,
    longitude       DECIMAL(9,6)  NOT NULL,
    time_zone       VARCHAR(64)   NOT NULL,          -- IANA zone, e.g. 'Asia/Karachi'
    is_active       BOOLEAN       NOT NULL DEFAULT TRUE,
    created_at_utc  DATETIME(6)   NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    updated_at_utc  DATETIME(6)   NULL,
    PRIMARY KEY (id),
    CONSTRAINT uq_locations_name_country UNIQUE (name, country_code),
    CONSTRAINT ck_locations_latitude  CHECK (latitude  BETWEEN -90  AND 90),
    CONSTRAINT ck_locations_longitude CHECK (longitude BETWEEN -180 AND 180)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
