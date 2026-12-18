-- 0013: room requirements WITH HISTORY. A change is a NEW row with its own effective_from_utc;
-- old rows are never updated or deleted, so we can always say which requirement applied at any moment.
-- The current requirement of a room = its newest row with effective_from_utc <= now.
-- created_by_user_id NULL = created by this migration (copied from the old rooms columns).

CREATE TABLE room_requirements (
    id                  INT UNSIGNED  NOT NULL AUTO_INCREMENT,
    room_id             INT UNSIGNED  NOT NULL,
    effective_from_utc  DATETIME(6)   NOT NULL,
    min_temp_c          DECIMAL(5,2)  NOT NULL,
    max_temp_c          DECIMAL(5,2)  NOT NULL,
    min_humidity_pct    DECIMAL(5,2)  NOT NULL,
    max_humidity_pct    DECIMAL(5,2)  NOT NULL,
    created_by_user_id  INT UNSIGNED  NULL,
    created_at_utc      DATETIME(6)   NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    PRIMARY KEY (id),
    CONSTRAINT uq_room_requirements_room_from UNIQUE (room_id, effective_from_utc),
    CONSTRAINT ck_room_requirements_temp CHECK (min_temp_c < max_temp_c),
    CONSTRAINT ck_room_requirements_humidity CHECK (min_humidity_pct >= 0 AND max_humidity_pct <= 100
                                                    AND min_humidity_pct < max_humidity_pct),
    CONSTRAINT fk_room_requirements_room FOREIGN KEY (room_id) REFERENCES rooms (id),
    CONSTRAINT fk_room_requirements_user FOREIGN KEY (created_by_user_id) REFERENCES users (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- Each existing room's limits become its first requirement (the old table had no minimum humidity: 0).
INSERT INTO room_requirements (room_id, effective_from_utc, min_temp_c, max_temp_c, min_humidity_pct, max_humidity_pct,
                               created_by_user_id, created_at_utc)
SELECT id, created_at_utc, min_temp_c, max_temp_c, 0, max_humidity_pct, NULL, UTC_TIMESTAMP(6)
FROM rooms;

-- The limits now live only in room_requirements (one source of truth).
ALTER TABLE rooms DROP CHECK ck_rooms_temp_range;
ALTER TABLE rooms DROP CHECK ck_rooms_humidity;
ALTER TABLE rooms DROP COLUMN min_temp_c, DROP COLUMN max_temp_c, DROP COLUMN max_humidity_pct;
