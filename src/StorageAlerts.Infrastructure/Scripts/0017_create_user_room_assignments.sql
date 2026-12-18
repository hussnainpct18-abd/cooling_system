-- 0017: which rooms a Room Operator works in. An operator sees and records stock only for these rooms.
-- Regional managers and Administrators are not limited (they need no rows here).

CREATE TABLE user_room_assignments (
    user_id         INT UNSIGNED NOT NULL,
    room_id         INT UNSIGNED NOT NULL,
    created_at_utc  DATETIME(6)  NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    PRIMARY KEY (user_id, room_id),
    INDEX ix_user_room_assignments_room (room_id),
    CONSTRAINT fk_user_room_assignments_user FOREIGN KEY (user_id) REFERENCES users (id),
    CONSTRAINT fk_user_room_assignments_room FOREIGN KEY (room_id) REFERENCES rooms (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
