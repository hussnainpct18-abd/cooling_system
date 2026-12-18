-- 0016: the alert rules' settings, editable by an Administrator (before: fixed values in appsettings.json).
-- The LOGIC of each rule stays in code (AlertRules.cs); this table holds what may be tuned:
-- severity, margin, lookahead hours and on/off. Past alerts keep the values in their snapshot.
--   source:          which reading the rule looks at (Observation / Forecast / None = no weather reading)
--   margin:          "near the limit" distance, °C for Heat/Cold rules (NULL = the rule has no margin)
--   lookahead_hours: how far ahead a Forecast rule looks (NULL for other rules)
-- The limits themselves come from the room: heat = effective max + cooling capacity,
-- cold = effective min - heating capacity, humidity = effective max humidity + dehumidify capacity.

CREATE TABLE alert_rules (
    code                VARCHAR(50)   NOT NULL,
    name                VARCHAR(100)  NOT NULL,
    description         VARCHAR(300)  NOT NULL,
    family              ENUM('Heat','Cold','Humidity','StaleData','RequirementConflict') NOT NULL,
    source              ENUM('Observation','Forecast','None') NOT NULL,
    severity            ENUM('Warning','Critical') NOT NULL,
    margin              DECIMAL(5,2)  NULL,
    lookahead_hours     INT           NULL,
    is_active           BOOLEAN       NOT NULL DEFAULT TRUE,
    sort_order          INT           NOT NULL,
    updated_at_utc      DATETIME(6)   NULL,
    updated_by_user_id  INT UNSIGNED  NULL,
    PRIMARY KEY (code),
    CONSTRAINT ck_alert_rules_margin CHECK (margin IS NULL OR margin BETWEEN 0 AND 30),
    CONSTRAINT ck_alert_rules_lookahead CHECK (lookahead_hours IS NULL OR lookahead_hours BETWEEN 1 AND 168),
    CONSTRAINT fk_alert_rules_user FOREIGN KEY (updated_by_user_id) REFERENCES users (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- One row per rule implemented in AlertRules.cs. Starting values = the old appsettings defaults.
INSERT INTO alert_rules (code, name, description, family, source, severity, margin, lookahead_hours, sort_order) VALUES
('HEAT_OBSERVED_ABOVE_LIMIT', 'Heat above limit',
 'Latest observation is above the heat limit (effective max + cooling capacity).', 'Heat', 'Observation', 'Critical', NULL, NULL, 10),
('HEAT_OBSERVED_NEAR_LIMIT', 'Heat near limit',
 'Latest observation is within the margin below the heat limit.', 'Heat', 'Observation', 'Warning', 2, NULL, 20),
('HEAT_FORECAST_ABOVE_LIMIT', 'Heat forecast above limit',
 'A forecast hour within the lookahead is above the heat limit.', 'Heat', 'Forecast', 'Warning', NULL, 48, 30),
('COLD_OBSERVED_BELOW_LIMIT', 'Cold below limit',
 'Latest observation is below the cold limit (effective min - heating capacity).', 'Cold', 'Observation', 'Critical', NULL, NULL, 40),
('COLD_OBSERVED_NEAR_LIMIT', 'Cold near limit',
 'Latest observation is within the margin above the cold limit.', 'Cold', 'Observation', 'Warning', 2, NULL, 50),
('COLD_FORECAST_BELOW_LIMIT', 'Cold forecast below limit',
 'A forecast hour within the lookahead is below the cold limit.', 'Cold', 'Forecast', 'Warning', NULL, 48, 60),
('HUMIDITY_OBSERVED_ABOVE_LIMIT', 'Humidity above limit',
 'Latest observation is above the humidity limit (effective max humidity + dehumidify capacity).', 'Humidity', 'Observation', 'Warning', NULL, NULL, 70),
('HUMIDITY_FORECAST_ABOVE_LIMIT', 'Humidity forecast above limit',
 'A forecast hour within the lookahead is above the humidity limit.', 'Humidity', 'Forecast', 'Warning', NULL, 48, 80),
('STALE_WEATHER_DATA', 'Weather data stale',
 'No successful weather fetch within Weather:StaleAfterMinutes: the risk is unknown.', 'StaleData', 'None', 'Warning', NULL, NULL, 90),
('REQUIREMENT_CONFLICT', 'Product requirement conflict',
 'Products stored together need ranges that do not overlap (or do not fit the room requirement).', 'RequirementConflict', 'None', 'Critical', NULL, NULL, 100);
