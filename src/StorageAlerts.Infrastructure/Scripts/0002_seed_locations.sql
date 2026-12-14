-- 0002: starter data. INSERT IGNORE skips rows that would break the
-- (name, country_code) UNIQUE constraint, so running it again is harmless.

INSERT IGNORE INTO locations (name, country_code, latitude, longitude, time_zone)
VALUES
    ('Karachi',   'PK', 24.860700, 67.001100, 'Asia/Karachi'),
    ('Lahore',    'PK', 31.549700, 74.343600, 'Asia/Karachi'),
    ('Islamabad', 'PK', 33.684400, 73.047900, 'Asia/Karachi'),
    ('Quetta',    'PK', 30.179800, 66.975000, 'Asia/Karachi');
