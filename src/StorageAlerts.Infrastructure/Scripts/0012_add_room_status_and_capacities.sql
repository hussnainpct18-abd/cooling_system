-- 0012: room status and the two other capacities of the brief.
--   status: Active rooms are evaluated by the rule engine; Maintenance / Offline rooms are not
--           (their open alerts are resolved as 'RoomNotOperational' when the status changes).
--   heating_capacity_c:      how many degrees WARMER than outside the room can stay (cold limit = min - this)
--   dehumidify_capacity_pct: how many % points DRIER than outside the room can stay (humidity limit = max + this)
--   storage_capacity + capacity_unit: how much the room holds (information only, e.g. 120 pallets).

ALTER TABLE rooms
    ADD COLUMN status                  ENUM('Active','Maintenance','Offline') NOT NULL DEFAULT 'Active' AFTER name,
    ADD COLUMN heating_capacity_c      DECIMAL(5,2)  NOT NULL DEFAULT 0 AFTER cooling_capacity_c,
    ADD COLUMN dehumidify_capacity_pct DECIMAL(5,2)  NOT NULL DEFAULT 0 AFTER heating_capacity_c,
    ADD COLUMN storage_capacity        DECIMAL(12,2) NULL AFTER dehumidify_capacity_pct,
    ADD COLUMN capacity_unit           VARCHAR(20)   NULL AFTER storage_capacity,
    ADD COLUMN updated_at_utc          DATETIME(6)   NULL,
    ADD CONSTRAINT ck_rooms_heating CHECK (heating_capacity_c >= 0),
    ADD CONSTRAINT ck_rooms_dehumidify CHECK (dehumidify_capacity_pct BETWEEN 0 AND 100),
    ADD CONSTRAINT ck_rooms_storage CHECK (storage_capacity IS NULL OR storage_capacity > 0);

-- Rooms created before this script used the global setting Alerts:ColdToleranceC = 5 °C as their cold margin.
-- Give them the same value as heating capacity, so their cold limit does not change.
UPDATE rooms SET heating_capacity_c = 5;
