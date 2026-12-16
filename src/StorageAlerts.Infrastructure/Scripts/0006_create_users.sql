-- 0006: people who can log in. One role per user (the three roles of the brief).
-- Passwords are NEVER stored: password_hash holds an ASP.NET Core Identity hash
-- (PBKDF2 with a random salt per user), produced by AspNetPasswordHasher.

CREATE TABLE users (
    id              INT UNSIGNED  NOT NULL AUTO_INCREMENT,
    username        VARCHAR(50)   NOT NULL,             -- login name, e.g. 'operator1'
    display_name    VARCHAR(100)  NOT NULL,             -- shown in the UI
    password_hash   VARCHAR(255)  NOT NULL,
    role            ENUM('RoomOperator','RegionalManager','Administrator') NOT NULL,
    is_active       BOOLEAN       NOT NULL DEFAULT TRUE, -- false = cannot log in (history kept)
    created_at_utc  DATETIME(6)   NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    PRIMARY KEY (id),
    CONSTRAINT uq_users_username UNIQUE (username)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
