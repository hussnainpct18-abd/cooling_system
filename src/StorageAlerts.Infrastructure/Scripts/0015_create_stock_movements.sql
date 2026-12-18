-- 0015: stock movements, APPEND-ONLY. Current stock is never stored: it is DERIVED as
-- SUM(quantity of In) - SUM(quantity of Out) per room and product, up to any moment ("as of").
-- A mistake is corrected with a new movement in the other direction, never by editing a row.
-- occurred_at_utc is the server's clock when the movement was recorded.

CREATE TABLE stock_movements (
    id                   BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    room_id              INT UNSIGNED    NOT NULL,
    product_id           INT UNSIGNED    NOT NULL,
    direction            ENUM('In','Out') NOT NULL,
    quantity             DECIMAL(12,3)   NOT NULL,
    reference            VARCHAR(200)    NULL,            -- delivery note, order number, free text
    occurred_at_utc      DATETIME(6)     NOT NULL,
    recorded_by_user_id  INT UNSIGNED    NOT NULL,
    PRIMARY KEY (id),
    INDEX ix_stock_movements_room_time (room_id, occurred_at_utc),
    INDEX ix_stock_movements_room_product (room_id, product_id, occurred_at_utc),
    CONSTRAINT ck_stock_movements_quantity CHECK (quantity > 0),
    CONSTRAINT fk_stock_movements_room FOREIGN KEY (room_id) REFERENCES rooms (id),
    CONSTRAINT fk_stock_movements_product FOREIGN KEY (product_id) REFERENCES products (id),
    CONSTRAINT fk_stock_movements_user FOREIGN KEY (recorded_by_user_id) REFERENCES users (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
