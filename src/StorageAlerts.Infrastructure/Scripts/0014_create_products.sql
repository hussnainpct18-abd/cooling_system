-- 0014: products and the conditions each one needs. A product in a room can make the room's
-- requirement STRICTER (effective range = room range intersected with every stocked product's range).

CREATE TABLE products (
    id                INT UNSIGNED  NOT NULL AUTO_INCREMENT,
    name              VARCHAR(100)  NOT NULL,
    unit              VARCHAR(20)   NOT NULL,             -- unit of measure for quantities, e.g. 'kg', 'litre'
    min_temp_c        DECIMAL(5,2)  NOT NULL,
    max_temp_c        DECIMAL(5,2)  NOT NULL,
    min_humidity_pct  DECIMAL(5,2)  NOT NULL,
    max_humidity_pct  DECIMAL(5,2)  NOT NULL,
    is_active         BOOLEAN       NOT NULL DEFAULT TRUE, -- false = soft deleted (history kept)
    created_at_utc    DATETIME(6)   NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    updated_at_utc    DATETIME(6)   NULL,
    PRIMARY KEY (id),
    CONSTRAINT uq_products_name UNIQUE (name),
    CONSTRAINT ck_products_temp CHECK (min_temp_c < max_temp_c),
    CONSTRAINT ck_products_humidity CHECK (min_humidity_pct >= 0 AND max_humidity_pct <= 100
                                           AND min_humidity_pct < max_humidity_pct)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
