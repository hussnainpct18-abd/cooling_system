# Entity-relationship diagram (generated from the real database)

Generated on **18 Dec 2026** from `information_schema` of the running MySQL 8.4 database
(`storage_alerts`, all 18 DbUp scripts applied). It shows exactly what the migrations create, nothing planned.

Editable picture: [`erd.drawio`](erd.drawio) · PNG: [`png/erd.png`](png/erd.png)

```mermaid
erDiagram
    weather_fetch_runs |o--o{ alert_evaluation_runs : "fetch_run_id"
    alerts ||--o{ alert_events : "alert_id"
    alert_evaluation_runs |o--o{ alert_events : "evaluation_run_id"
    users |o--o{ alert_events : "user_id"
    users |o--o{ alert_rules : "updated_by_user_id"
    alert_evaluation_runs ||--o{ alerts : "raised_by_evaluation_run_id"
    weather_readings |o--o{ alerts : "first_reading_id"
    weather_readings |o--o{ alerts : "latest_reading_id"
    users |o--o{ alerts : "resolved_by_user_id"
    rooms ||--o{ alerts : "room_id"
    rooms ||--o{ room_requirements : "room_id"
    users |o--o{ room_requirements : "created_by_user_id"
    locations ||--o{ rooms : "location_id"
    products ||--o{ stock_movements : "product_id"
    rooms ||--o{ stock_movements : "room_id"
    users ||--o{ stock_movements : "recorded_by_user_id"
    rooms ||--o{ user_room_assignments : "room_id"
    users ||--o{ user_room_assignments : "user_id"
    locations ||--o{ weather_fetch_attempts : "location_id"
    weather_fetch_runs ||--o{ weather_fetch_attempts : "run_id"
    locations ||--o{ weather_readings : "location_id"
    weather_fetch_runs ||--o{ weather_readings : "fetch_run_id"

    alert_evaluation_runs {
        bigint_unsigned id PK "auto_increment"
        enum trigger_type "AfterFetch | Manual | Simulation"
        bigint_unsigned fetch_run_id FK "fk_alert_evaluation_runs_fetch; nullable"
        datetime_6 started_at_utc
        datetime_6 finished_at_utc "nullable"
        enum status "Running | Succeeded | Failed | Skipped"
        int rooms_evaluated "default 0"
        int alerts_raised "default 0"
        int alerts_escalated "default 0"
        int alerts_repeated "default 0"
        int alerts_resolved "default 0"
        varchar_1000 error_summary "nullable"
    }

    alert_events {
        bigint_unsigned id PK "auto_increment"
        bigint_unsigned alert_id FK "fk_alert_events_alert"
        enum event_type "Raised | Escalated | Acknowledged | Resolved"
        datetime_6 at_utc
        int_unsigned user_id FK "fk_alert_events_user; nullable"
        enum from_severity "Warning | Critical; nullable"
        enum to_severity "Warning | Critical; nullable"
        varchar_500 note "nullable"
        bigint_unsigned evaluation_run_id FK "fk_alert_events_run; nullable"
    }

    alert_rules {
        varchar_50 code PK
        varchar_100 name
        varchar_300 description
        enum family "Heat | Cold | Humidity | StaleData | RequirementConflict"
        enum source "Observation | Forecast | None"
        enum severity "Warning | Critical"
        decimal_5_2 margin "nullable"
        int lookahead_hours "nullable"
        tinyint_1 is_active "default 1"
        int sort_order
        datetime_6 updated_at_utc "nullable"
        int_unsigned updated_by_user_id FK "fk_alert_rules_user; nullable"
    }

    alerts {
        bigint_unsigned id PK "auto_increment"
        int_unsigned room_id FK "fk_alerts_room"
        enum family "Heat | Cold | Humidity | StaleData | RequirementConflict"
        enum severity "Warning | Critical"
        enum state "Open | Acknowledged | Resolved"
        varchar_50 rule_code
        varchar_300 summary
        datetime_6 raised_at_utc
        datetime_6 last_seen_at_utc
        datetime_6 updated_at_utc
        int occurrence_count "default 1"
        int consecutive_clear_checks "default 0"
        tinyint_1 forecast_only
        datetime_6 expected_at_utc "nullable"
        bigint_unsigned first_reading_id FK "fk_alerts_first_reading; nullable"
        bigint_unsigned latest_reading_id FK "fk_alerts_latest_reading; nullable"
        json snapshot_json
        bigint_unsigned raised_by_evaluation_run_id FK "fk_alerts_evaluation_run"
        datetime_6 resolved_at_utc "nullable"
        int_unsigned resolved_by_user_id FK "fk_alerts_resolved_by; nullable"
        enum resolution_reason "Manual | ConditionCleared | ForecastDidNotOccur | RoomNotOperational; nullable"
        int row_version "default 1"
        varchar_40 open_key UK "nullable"
    }

    locations {
        int_unsigned id PK "auto_increment"
        varchar_100 name UK
        char_2 country_code UK
        decimal_9_6 latitude
        decimal_9_6 longitude
        varchar_64 time_zone
        tinyint_1 is_active "default 1"
        datetime_6 created_at_utc "default UTC_TIMESTAMP(6)"
        datetime_6 updated_at_utc "nullable"
    }

    products {
        int_unsigned id PK "auto_increment"
        varchar_100 name UK
        varchar_20 unit
        decimal_5_2 min_temp_c
        decimal_5_2 max_temp_c
        decimal_5_2 min_humidity_pct
        decimal_5_2 max_humidity_pct
        tinyint_1 is_active "default 1"
        datetime_6 created_at_utc "default UTC_TIMESTAMP(6)"
        datetime_6 updated_at_utc "nullable"
    }

    room_requirements {
        int_unsigned id PK "auto_increment"
        int_unsigned room_id FK,UK "fk_room_requirements_room"
        datetime_6 effective_from_utc UK
        decimal_5_2 min_temp_c
        decimal_5_2 max_temp_c
        decimal_5_2 min_humidity_pct
        decimal_5_2 max_humidity_pct
        int_unsigned created_by_user_id FK "fk_room_requirements_user; nullable"
        datetime_6 created_at_utc "default UTC_TIMESTAMP(6)"
    }

    rooms {
        int_unsigned id PK "auto_increment"
        int_unsigned location_id FK "fk_rooms_location"
        varchar_20 code UK
        varchar_100 name
        enum status "Active | Maintenance | Offline; default Active"
        decimal_5_2 cooling_capacity_c
        decimal_5_2 heating_capacity_c "default 0.00"
        decimal_5_2 dehumidify_capacity_pct "default 0.00"
        decimal_12_2 storage_capacity "nullable"
        varchar_20 capacity_unit "nullable"
        tinyint_1 is_active "default 1"
        datetime_6 created_at_utc "default UTC_TIMESTAMP(6)"
        datetime_6 updated_at_utc "nullable"
    }

    stock_movements {
        bigint_unsigned id PK "auto_increment"
        int_unsigned room_id FK "fk_stock_movements_room"
        int_unsigned product_id FK "fk_stock_movements_product"
        enum direction "In | Out"
        decimal_12_3 quantity
        varchar_200 reference "nullable"
        datetime_6 occurred_at_utc
        int_unsigned recorded_by_user_id FK "fk_stock_movements_user"
    }

    user_room_assignments {
        int_unsigned user_id PK,FK "fk_user_room_assignments_user"
        int_unsigned room_id PK,FK "fk_user_room_assignments_room"
        datetime_6 created_at_utc "default UTC_TIMESTAMP(6)"
    }

    users {
        int_unsigned id PK "auto_increment"
        varchar_50 username UK
        varchar_100 display_name
        varchar_255 password_hash
        enum role "RoomOperator | RegionalManager | Administrator"
        tinyint_1 is_active "default 1"
        datetime_6 created_at_utc "default UTC_TIMESTAMP(6)"
    }

    weather_fetch_attempts {
        bigint_unsigned id PK "auto_increment"
        bigint_unsigned run_id FK "fk_weather_fetch_attempts_run"
        int_unsigned location_id FK "fk_weather_fetch_attempts_location"
        tinyint_1 succeeded
        int http_status "nullable"
        int duration_ms
        int readings_stored "default 0"
        varchar_1000 error_message "nullable"
        datetime_6 created_at_utc "default UTC_TIMESTAMP(6)"
    }

    weather_fetch_runs {
        bigint_unsigned id PK "auto_increment"
        enum trigger_type "Scheduled | Manual | Simulated"
        datetime_6 started_at_utc
        datetime_6 finished_at_utc "nullable"
        enum status "Running | Succeeded | PartialFailure | Failed | Skipped"
        int locations_total "default 0"
        int locations_succeeded "default 0"
        int locations_failed "default 0"
        int readings_stored "default 0"
        varchar_1000 error_summary "nullable"
    }

    weather_readings {
        bigint_unsigned id PK "auto_increment"
        int_unsigned location_id FK,UK "fk_weather_readings_location"
        bigint_unsigned fetch_run_id FK "fk_weather_readings_run"
        enum reading_type UK "Observation | Forecast"
        datetime_6 valid_at_utc UK
        datetime_6 fetched_at_utc UK
        decimal_5_2 temperature_c
        decimal_5_2 humidity_pct
        varchar_50 source
    }
```

## Keys, indexes and checks (from `information_schema.STATISTICS`, `KEY_COLUMN_USAGE`, `CHECK_CONSTRAINTS`)

| Table | Name | Type | Columns |
|---|---|---|---|
| `alert_evaluation_runs` | `PRIMARY` | PK | `id` |
| `alert_evaluation_runs` | `ix_alert_evaluation_runs_fetch` | INDEX | `fetch_run_id` |
| `alert_evaluation_runs` | `ix_alert_evaluation_runs_started` | INDEX | `started_at_utc` |
| `alert_evaluation_runs` | `fk_alert_evaluation_runs_fetch` | FK → `weather_fetch_runs.id` | `fetch_run_id` |
| `alert_events` | `PRIMARY` | PK | `id` |
| `alert_events` | `ix_alert_events_alert` | INDEX | `alert_id, at_utc` |
| `alert_events` | `fk_alert_events_alert` | FK → `alerts.id` | `alert_id` |
| `alert_events` | `fk_alert_events_run` | FK → `alert_evaluation_runs.id` | `evaluation_run_id` |
| `alert_events` | `fk_alert_events_user` | FK → `users.id` | `user_id` |
| `alert_rules` | `PRIMARY` | PK | `code` |
| `alert_rules` | `fk_alert_rules_user` | FK → `users.id` | `updated_by_user_id` |
| `alert_rules` | `ck_alert_rules_lookahead` | CHECK | `((lookahead_hours is null) or (lookahead_hours between 1 and 168))` |
| `alert_rules` | `ck_alert_rules_margin` | CHECK | `((margin is null) or (margin between 0 and 30))` |
| `alerts` | `PRIMARY` | PK | `id` |
| `alerts` | `ix_alerts_room` | INDEX | `room_id` |
| `alerts` | `ix_alerts_state_raised` | INDEX | `state, raised_at_utc` |
| `alerts` | `ix_alerts_updated` | INDEX | `updated_at_utc` |
| `alerts` | `uq_alerts_open_key` | UNIQUE | `open_key` |
| `alerts` | `fk_alerts_evaluation_run` | FK → `alert_evaluation_runs.id` | `raised_by_evaluation_run_id` |
| `alerts` | `fk_alerts_first_reading` | FK → `weather_readings.id` | `first_reading_id` |
| `alerts` | `fk_alerts_latest_reading` | FK → `weather_readings.id` | `latest_reading_id` |
| `alerts` | `fk_alerts_resolved_by` | FK → `users.id` | `resolved_by_user_id` |
| `alerts` | `fk_alerts_room` | FK → `rooms.id` | `room_id` |
| `locations` | `PRIMARY` | PK | `id` |
| `locations` | `uq_locations_name_country` | UNIQUE | `name, country_code` |
| `locations` | `ck_locations_latitude` | CHECK | `(latitude between -(90) and 90)` |
| `locations` | `ck_locations_longitude` | CHECK | `(longitude between -(180) and 180)` |
| `products` | `PRIMARY` | PK | `id` |
| `products` | `uq_products_name` | UNIQUE | `name` |
| `products` | `ck_products_humidity` | CHECK | `((min_humidity_pct >= 0) and (max_humidity_pct <= 100) and (min_humidity_pct < max_humidity_pct))` |
| `products` | `ck_products_temp` | CHECK | `(min_temp_c < max_temp_c)` |
| `room_requirements` | `PRIMARY` | PK | `id` |
| `room_requirements` | `uq_room_requirements_room_from` | UNIQUE | `room_id, effective_from_utc` |
| `room_requirements` | `fk_room_requirements_room` | FK → `rooms.id` | `room_id` |
| `room_requirements` | `fk_room_requirements_user` | FK → `users.id` | `created_by_user_id` |
| `room_requirements` | `ck_room_requirements_humidity` | CHECK | `((min_humidity_pct >= 0) and (max_humidity_pct <= 100) and (min_humidity_pct < max_humidity_pct))` |
| `room_requirements` | `ck_room_requirements_temp` | CHECK | `(min_temp_c < max_temp_c)` |
| `rooms` | `PRIMARY` | PK | `id` |
| `rooms` | `ix_rooms_location` | INDEX | `location_id` |
| `rooms` | `uq_rooms_code` | UNIQUE | `code` |
| `rooms` | `fk_rooms_location` | FK → `locations.id` | `location_id` |
| `rooms` | `ck_rooms_capacity` | CHECK | `(cooling_capacity_c >= 0)` |
| `rooms` | `ck_rooms_dehumidify` | CHECK | `(dehumidify_capacity_pct between 0 and 100)` |
| `rooms` | `ck_rooms_heating` | CHECK | `(heating_capacity_c >= 0)` |
| `rooms` | `ck_rooms_storage` | CHECK | `((storage_capacity is null) or (storage_capacity > 0))` |
| `stock_movements` | `PRIMARY` | PK | `id` |
| `stock_movements` | `ix_stock_movements_room_product` | INDEX | `room_id, product_id, occurred_at_utc` |
| `stock_movements` | `ix_stock_movements_room_time` | INDEX | `room_id, occurred_at_utc` |
| `stock_movements` | `fk_stock_movements_product` | FK → `products.id` | `product_id` |
| `stock_movements` | `fk_stock_movements_room` | FK → `rooms.id` | `room_id` |
| `stock_movements` | `fk_stock_movements_user` | FK → `users.id` | `recorded_by_user_id` |
| `stock_movements` | `ck_stock_movements_quantity` | CHECK | `(quantity > 0)` |
| `user_room_assignments` | `PRIMARY` | PK | `user_id, room_id` |
| `user_room_assignments` | `ix_user_room_assignments_room` | INDEX | `room_id` |
| `user_room_assignments` | `fk_user_room_assignments_room` | FK → `rooms.id` | `room_id` |
| `user_room_assignments` | `fk_user_room_assignments_user` | FK → `users.id` | `user_id` |
| `users` | `PRIMARY` | PK | `id` |
| `users` | `uq_users_username` | UNIQUE | `username` |
| `weather_fetch_attempts` | `PRIMARY` | PK | `id` |
| `weather_fetch_attempts` | `ix_weather_fetch_attempts_location` | INDEX | `location_id, created_at_utc` |
| `weather_fetch_attempts` | `fk_weather_fetch_attempts_location` | FK → `locations.id` | `location_id` |
| `weather_fetch_attempts` | `fk_weather_fetch_attempts_run` | FK → `weather_fetch_runs.id` | `run_id` |
| `weather_fetch_runs` | `PRIMARY` | PK | `id` |
| `weather_fetch_runs` | `ix_weather_fetch_runs_started` | INDEX | `started_at_utc` |
| `weather_readings` | `PRIMARY` | PK | `id` |
| `weather_readings` | `ix_weather_lookup` | INDEX | `location_id, reading_type, valid_at_utc` |
| `weather_readings` | `uq_weather_reading` | UNIQUE | `location_id, reading_type, valid_at_utc, fetched_at_utc` |
| `weather_readings` | `fk_weather_readings_location` | FK → `locations.id` | `location_id` |
| `weather_readings` | `fk_weather_readings_run` | FK → `weather_fetch_runs.id` | `fetch_run_id` |
| `weather_readings` | `ck_weather_readings_humidity` | CHECK | `(humidity_pct between 0 and 100)` |

`schemaversions` (DbUp's own journal: `schemaversionid` PK, `scriptname`, `applied`) is not part of the
business model and is left out of the picture.

**Cardinality.** A `NOT NULL` FK column is drawn as "exactly one" (`||`), a nullable one as "zero or one"
(`|o`, e.g. `alerts.resolved_by_user_id` is empty until someone resolves the alert). The parent side can always
have zero or many children (`o{`). The line label is the FK column.

**Stock is not a table.** There is no "stock" column anywhere: the stock of a product in a room is
`SUM(In) − SUM(Out)` over `stock_movements`, up to the moment asked for.

**Finding:** `ix_weather_lookup (location_id, reading_type, valid_at_utc)` is the left part of the unique
key `uq_weather_reading`, which MySQL can already use for the same lookups. The extra index costs disk
and insert time without speeding up any query. See the specification, "Holes we found ourselves".

## How to regenerate

```sql
SELECT TABLE_NAME, COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE, COLUMN_KEY, COLUMN_DEFAULT
FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = 'storage_alerts' ORDER BY TABLE_NAME, ORDINAL_POSITION;

SELECT CONSTRAINT_NAME, TABLE_NAME, COLUMN_NAME, REFERENCED_TABLE_NAME, REFERENCED_COLUMN_NAME
FROM information_schema.KEY_COLUMN_USAGE WHERE TABLE_SCHEMA = 'storage_alerts';

SELECT TABLE_NAME, INDEX_NAME, NON_UNIQUE, GROUP_CONCAT(COLUMN_NAME ORDER BY SEQ_IN_INDEX)
FROM information_schema.STATISTICS WHERE TABLE_SCHEMA = 'storage_alerts' GROUP BY 1, 2, 3;
```
