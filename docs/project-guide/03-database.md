# 3. Database guide

[← Index](../project-guide.md)

> **Analogy:** the database is a set of notebooks, one per kind of thing. A **foreign key** is a note in the margin: "see page 12 of the Rooms notebook". A **UNIQUE key** is a rule: "two pages may never have the same thing written here". A **CHECK** is a rule like "this number must be between 0 and 100".

**How this was checked.** The diagram and key table were made from the **running** database (`storage_alerts`, MySQL 8.4), using read-only `SELECT`s on `information_schema` (COLUMNS, KEY_COLUMN_USAGE, STATISTICS, CHECK_CONSTRAINTS). The result was compared with the 18 scripts in `src/StorageAlerts.Infrastructure/Scripts/`.
- `schemaversions` has 18 rows, so all scripts have been applied.
- The live tables match the scripts.

The same diagram, plus a full key/index table, is in [`docs/diagrams/erd.md`](../diagrams/erd.md).

## 3.1 ER diagram (from the real schema)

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

**Facts about the whole schema:**
- 14 business tables, plus DbUp's journal `schemaversions`.
- **Nothing is ever hard-deleted**, except a user's room assignments, which are replaced (`DeleteAssignmentsSql`, `src/StorageAlerts.Infrastructure/Repositories/UserRepository.cs:41`). Every "delete" endpoint sets `is_active = 0` instead.
- All times are `DATETIME(6)` columns named `*_utc`. The MySQL server itself runs at `+00:00` (`docker-compose.yml`).
- Stock is **not a column**. It is computed as `SUM(In) − SUM(Out)` over `stock_movements` (`src/StorageAlerts.Infrastructure/Repositories/StockRepository.cs`).

## 3.2 One section per table

### `locations` — the cities (script 0001, seeded by 0002)
- **Stores:** one row per city: name, 2-letter `country_code`, `latitude`/`longitude`, IANA `time_zone` (e.g. `Asia/Karachi`), `is_active`.
- **Constraints:**
  - `uq_locations_name_country (name, country_code)`;
  - `ck_locations_latitude` (−90..90);
  - `ck_locations_longitude` (−180..180).
- **Who writes:** `LocationRepository` (INSERT L45, UPDATE L51/L63), called by `LocationService`. Script `0002_seed_locations.sql` seeds Karachi, Lahore, Islamabad and Quetta, all `Asia/Karachi`.
- **Who reads:**
  - the ingestion run, which loads active locations to fetch;
  - rooms (the join for city name);
  - weather queries;
  - the frontend (Overview, filters, clock).
- **Design decisions:**
  - The time zone is stored **per city**, so the UI can show local time. The data itself stays in UTC.
  - "Delete" = deactivate. It is refused (409) while the location still has active rooms (`LocationService.cs:153`).

### `weather_fetch_runs` — one row per fetch run (0003, 0008 adds `Simulated`)
- **Stores:** `trigger_type` (Scheduled | Manual | Simulated), start/finish, `status` (Running | Succeeded | PartialFailure | Failed | Skipped), counters, `error_summary`.
- **Who writes:**
  - `WeatherFetchRunRepository`, called by `WeatherIngestionService` (insert Running, then update the final status);
  - `DemoService`, which inserts an already-finished `Simulated` run (`src/StorageAlerts.Application/Demo/Demo.cs:110-120`).
- **Who reads:**
  - `GET /api/weather/fetch-runs`;
  - the frontend `FetchRunStrip`, `FetchRunsPage` and `FetchRunDetailPage`;
  - `WeatherFreshnessHealthCheck`.
- **Design decisions:**
  - A run that could not take the lock is **still recorded**, as `Skipped`, so you can see that a second run was refused.
  - This is the **audit trail** of every fetch.

### `weather_fetch_attempts` — one row per city per run (0004)
- **Stores:** `run_id`, `location_id`, `succeeded`, `http_status`, `duration_ms`, `readings_stored`, `error_message`.
- **Who writes:** `WeatherFetchRunRepository` (INSERT L41), once per city during ingestion, and once by the demo simulation.
- **Who reads:**
  - the fetch-run detail endpoint;
  - **staleness**: the evaluation uses the last *successful* attempt per city to decide "is the weather stale?" (`AlertEvaluationService`).
- **Design decision:** a failure in **one** city is recorded per city. The run is then `PartialFailure`, not a total failure.

### `weather_readings` — observations and forecasts (0005)
- **Stores:**
  - `location_id`, `fetch_run_id`, `reading_type` (Observation | Forecast);
  - `valid_at_utc` (the hour the value is *for*) and `fetched_at_utc` (when *we* got it);
  - `temperature_c`, `humidity_pct`;
  - `source` (`open-meteo`, `fake` or `simulation`).
- **Constraints:**
  - `uq_weather_reading (location_id, reading_type, valid_at_utc, fetched_at_utc)` (`0005_create_weather_readings.sql:18`);
  - `ck_weather_readings_humidity`;
  - extra index `ix_weather_lookup` (L19).
- **Who writes:**
  - `WeatherReadingRepository`: `INSERT IGNORE` for real fetches (L26), plain `INSERT` for the demo (L34).
- **Who reads:**
  - the rule engine (latest observation + latest forecast batch per city);
  - `GET /api/weather/readings`;
  - `GET /api/locations/{id}/weather/latest`.
- **Design decisions:**
  - **Forecast vs actual:** every forecast is kept with its `fetched_at_utc`, so you can later compare what was predicted with what happened (brief problem 3). Old forecasts are never overwritten.
  - `INSERT IGNORE` makes a re-run harmless.
  - `ix_weather_lookup` is redundant with the left part of the unique key (Issue I-24).

### `users` (0006)
- **Stores:** `username` (unique), `display_name`, `password_hash` (ASP.NET Identity PBKDF2 format, `src/StorageAlerts.Infrastructure/Auth/AspNetPasswordHasher.cs`), `role`, `is_active`.
- **Who writes:** `UserRepository` (via `UserService`) and `DemoDataSeeder`.
- **Who reads:** `AuthService.LoginAsync`; the admin Users tab.
- **Design decision:** the password is never stored, only its hash. A failed login is logged with the username only (`AuthService.cs:49-50`).

### `rooms` (0007, extended by 0012, limit columns removed by 0013)
- **Stores:**
  - `location_id`, unique `code` (e.g. `KHI-01`), `name`;
  - `status` (Active | Maintenance | Offline) and `is_active`;
  - machine capacities `cooling_capacity_c`, `heating_capacity_c`, `dehumidify_capacity_pct`;
  - optional `storage_capacity` + `capacity_unit`.
- **Constraints:** `uq_rooms_code`, `ck_rooms_capacity`, `ck_rooms_heating`, `ck_rooms_dehumidify`, `ck_rooms_storage`.
- **Who writes:** `RoomRepository`: create (with its first requirement, in one transaction, L124-127), update, `ChangeStatusAsync` (L158).
- **Who reads:**
  - almost everything;
  - the rule engine reads "evaluable" rooms (`EvaluableSql`, L39).
- **Design decisions:**
  - Status and `is_active` are two different ideas. **Status** says "is it running?". **is_active** says "does it still exist in our list?".
  - Moving a room out of Active resolves its open alerts as `RoomNotOperational` **in the same transaction** (`ResolveRoomAlertsSql`, L70-78).

### `room_requirements` — the room's target range, with history (0013)
- **Stores:** `room_id`, `effective_from_utc`, min/max temperature, min/max humidity, `created_by_user_id`.
- **Constraints:**
  - `uq_room_requirements_room_from (room_id, effective_from_utc)`;
  - temperature and humidity CHECKs (`min < max`).
- **Who writes:**
  - `RoomRequirementRepository.AddAsync` (L82), called from `RoomService.AddRequirementAsync`;
  - room creation.
- **Who reads:**
  - the "current" requirement = the newest row with `effective_from_utc ≤ now` (`CurrentSql`, L34; `CurrentForAllSql`, L42);
  - the Requirement history sheet.
- **Design decision:** **insert-only history.**
  - You never edit a requirement. You add a new one that starts now or later.
  - Starting in the past is refused (`RoomService.cs:341`), so old alerts can always be explained by the rule that was valid then.

### `alert_evaluation_runs` — one row per rule-engine run (0009)
- **Stores:** `trigger_type` (AfterFetch | Manual | Simulation), optional `fetch_run_id`, `status` (Running | Succeeded | Failed | Skipped), counters (rooms evaluated, alerts raised / escalated / repeated / resolved), `error_summary`.
- **Who writes:** `AlertEvaluationRunRepository` (INSERT L13, UPDATE L23).
- **Who reads:**
  - `GET /api/alerts/evaluations`;
  - `EvaluationsPage`;
  - each alert's `raised_by_evaluation_run_id`.
- **Design decision:** the audit trail of the rule engine. It links an alert back to the fetch that caused it.

### `alerts` (0010, reasons extended by 0018)
- **Stores:**
  - `room_id`, `family` (Heat | Cold | Humidity | StaleData | RequirementConflict), `severity` (Warning | Critical), `state` (Open | Acknowledged | Resolved);
  - `rule_code`, `summary`;
  - times: raised, last seen, updated, `expected_at_utc` (for a forecast);
  - `occurrence_count`, `consecutive_clear_checks`, `forecast_only`;
  - first/latest reading ids, `snapshot_json`;
  - resolution fields;
  - `row_version`;
  - the generated `open_key`.
- **Key trick (dedup):**
  - `open_key` = `CONCAT(room_id, ':', family)` while not Resolved, otherwise NULL (`0010_create_alerts.sql:33`). It has a UNIQUE index, `uq_alerts_open_key` (L36).
  - MySQL allows many NULLs in a UNIQUE index, so the rule is: **at most one unresolved alert per room per family**. That stops alert storms in the database itself.
- **Who writes:**
  - `AlertRepository`: `RaiseAsync` (transaction, L182-185), `RepeatAsync` (L213), `EscalateAsync` (L222), `AddClearCheckAsync` (L243), `AutoResolveAsync` (L250), and `UserActionAsync` for acknowledge/resolve (L352, `FOR UPDATE`);
  - `RoomRepository.ChangeStatusAsync`.
- **Who reads:** alert list/detail/summary, the polling, and the rule engine (`GetUnresolvedAsync`, L174).
- **Design decisions:**
  - `snapshot_json` freezes "why it fired" (limits, readings, products) at raise time.
  - `row_version` is for optimistic concurrency on user actions.

### `alert_events` — the alert's diary (0011)
- **Stores:** `alert_id`, `event_type` (Raised | Escalated | Acknowledged | Resolved), `at_utc`, `user_id` (NULL = the system), from/to severity, `note`, `evaluation_run_id`.
- **Who writes:** `AlertRepository` (`InsertEventSql`, L83) inside the same transaction as the alert change; `RoomRepository` (L71).
- **Who reads:** `GET /api/alerts/{id}` (the timeline).
- **Design decision:** append-only, so there is a full audit of who did what and when (brief problem 7).

### `products` (0014)
- **Stores:** unique `name`, `unit`, min/max temperature, min/max humidity, `is_active`.
- **Who writes:** `ProductRepository`, via `ProductService`.
- **Who reads:**
  - `RoomConditions` (stricter limits from stored products);
  - the stock screens;
  - the Products tab.
- **Design decision:** deactivating a product that is still in stock somewhere is refused (409, `ProductService.cs:133`).

### `stock_movements` (0015)
- **Stores:** `room_id`, `product_id`, `direction` (In | Out), `quantity` (> 0, `DECIMAL(12,3)`), `reference`, `occurred_at_utc`, `recorded_by_user_id`.
- **Indexes:** `ix_stock_movements_room_time`, `ix_stock_movements_room_product` (`0015_create_stock_movements.sql:16-17`).
- **Who writes:** `StockRepository.RecordAsync` (L107). It locks the room row with `SELECT … FOR UPDATE` (L48, L112), then checks the stock and inserts.
- **Who reads:**
  - the stock panel (`GET /stock?asOfUtc`);
  - the movement history;
  - `RoomConditions` (which products are present);
  - `ProductService` (where a product is held).
- **Design decision:** a ledger, like a bank statement. Stock "as of any time" is just a SUM up to that time.

### `alert_rules` (0016)
- **Stores:** `code` (PK), `name`, `description`, `family`, `source`, `severity`, `margin`, `lookahead_hours`, `is_active`, `sort_order`, who/when updated.
- **Seed:** 10 rows (`0016_create_alert_rules.sql:29-49`):

| code | family | source | severity | margin | lookahead |
|---|---|---|---|---|---|
| `HEAT_OBSERVED_ABOVE_LIMIT` | Heat | Observation | Critical | – | – |
| `HEAT_OBSERVED_NEAR_LIMIT` | Heat | Observation | Warning | 2 | – |
| `HEAT_FORECAST_ABOVE_LIMIT` | Heat | Forecast | Warning | – | 48 |
| `COLD_OBSERVED_BELOW_LIMIT` | Cold | Observation | Critical | – | – |
| `COLD_OBSERVED_NEAR_LIMIT` | Cold | Observation | Warning | 2 | – |
| `COLD_FORECAST_BELOW_LIMIT` | Cold | Forecast | Warning | – | 48 |
| `HUMIDITY_OBSERVED_ABOVE_LIMIT` | Humidity | Observation | Warning | – | – |
| `HUMIDITY_FORECAST_ABOVE_LIMIT` | Humidity | Forecast | Warning | – | 48 |
| `STALE_WEATHER_DATA` | StaleData | None | Warning | – | – |
| `REQUIREMENT_CONFLICT` | RequirementConflict | None | Critical | – | – |

- **Constraints:** `ck_alert_rules_margin` (0..30), `ck_alert_rules_lookahead` (1..168).
- **Who writes:** `AlertRuleRepository` (UPDATE L21), via `AlertRuleAdmin`.
- **Who reads:** the rule engine, at the start of each run.
- **Design decision:** an admin can change thresholds **without a redeploy**. The *logic* stays in code (`AlertRules.cs`); only the numbers and the on/off switch are data.

### `user_room_assignments` (0017)
- **Stores:** `(user_id, room_id)` pairs, PK on both.
- **Who writes:**
  - `UserRepository.ReplaceAssignmentsAsync`: delete all, then insert, in one transaction (L126-129);
  - the seeder, which assigns operator1 → KHI-01, KHI-02.
- **Who reads:** `RoomAccess` (`GetAssignedRoomIdsAsync`, `UserRepository.cs:110`).
- **Design decision:** a join table, so one room can have many operators and one operator many rooms.

## 3.3 Migration list (`src/StorageAlerts.Infrastructure/Scripts/`)

Run by DbUp at API start (`Program.cs:33` → `DatabaseMigrator`). DbUp tries up to 10 times, 3 s apart (`appsettings.json` `Database:*`).

| # | File | What it does |
|---|---|---|
| 0001 | `0001_create_locations.sql` | `locations` table |
| 0002 | `0002_seed_locations.sql` | 4 Pakistani cities |
| 0003 | `0003_create_weather_fetch_runs.sql` | `weather_fetch_runs` |
| 0004 | `0004_create_weather_fetch_attempts.sql` | `weather_fetch_attempts` |
| 0005 | `0005_create_weather_readings.sql` | `weather_readings` + unique key |
| 0006 | `0006_create_users.sql` | `users` |
| 0007 | `0007_create_rooms.sql` | `rooms` (first version, with limits on the room) |
| 0008 | `0008_add_simulated_fetch_trigger.sql` | adds `Simulated` to `weather_fetch_runs.trigger_type` |
| 0009 | `0009_create_alert_evaluation_runs.sql` | `alert_evaluation_runs` |
| 0010 | `0010_create_alerts.sql` | `alerts` + generated `open_key` |
| 0011 | `0011_create_alert_events.sql` | `alert_events` |
| 0012 | `0012_add_room_status_and_capacities.sql` | `status`, heating/dehumidify capacity, storage capacity |
| 0013 | `0013_create_room_requirements.sql` | `room_requirements`; copies the old room limits in, then drops them from `rooms` |
| 0014 | `0014_create_products.sql` | `products` |
| 0015 | `0015_create_stock_movements.sql` | `stock_movements` |
| 0016 | `0016_create_alert_rules.sql` | `alert_rules` + 10 seed rules |
| 0017 | `0017_create_user_room_assignments.sql` | `user_room_assignments` |
| 0018 | `0018_add_room_not_operational_reason.sql` | adds `RoomNotOperational` to `alerts.resolution_reason` |
