# Entity-relationship diagram (generated from the real database)

Generated on **16 Dec 2026** from `information_schema` of the running MySQL 8.4 database
(`storage_alerts`, all 5 DbUp scripts applied). It shows exactly what the migrations create, nothing planned.

Editable picture: [`erd.drawio`](erd.drawio) · PNG: [`png/erd.png`](png/erd.png)

```mermaid
erDiagram
    locations ||--o{ weather_fetch_attempts : "is fetched in"
    locations ||--o{ weather_readings : "has"
    weather_fetch_runs ||--o{ weather_fetch_attempts : "has one per location"
    weather_fetch_runs ||--o{ weather_readings : "produced"

    locations {
        int_unsigned id PK "auto_increment"
        varchar_100 name UK "uq_locations_name_country (name, country_code)"
        char_2 country_code UK
        decimal_9_6 latitude "CHECK -90..90"
        decimal_9_6 longitude "CHECK -180..180"
        varchar_64 time_zone "IANA, e.g. Asia/Karachi"
        tinyint_1 is_active "default 1 (soft delete)"
        datetime_6 created_at_utc "default UTC_TIMESTAMP(6)"
        datetime_6 updated_at_utc "nullable"
    }

    weather_fetch_runs {
        bigint_unsigned id PK "auto_increment"
        enum trigger_type "Scheduled | Manual"
        datetime_6 started_at_utc "ix_weather_fetch_runs_started"
        datetime_6 finished_at_utc "nullable"
        enum status "Running | Succeeded | PartialFailure | Failed | Skipped"
        int locations_total "default 0"
        int locations_succeeded "default 0"
        int locations_failed "default 0"
        int readings_stored "default 0"
        varchar_1000 error_summary "nullable"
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

    weather_readings {
        bigint_unsigned id PK "auto_increment"
        int_unsigned location_id FK,UK "fk_weather_readings_location"
        bigint_unsigned fetch_run_id FK "fk_weather_readings_run"
        enum reading_type UK "Observation | Forecast"
        datetime_6 valid_at_utc UK "time the weather applies to"
        datetime_6 fetched_at_utc UK "time we downloaded it"
        decimal_5_2 temperature_c
        decimal_5_2 humidity_pct "CHECK 0..100"
        varchar_50 source "open-meteo | fake"
    }
```

## Keys and indexes (from `information_schema.STATISTICS` / `TABLE_CONSTRAINTS`)

| Table | Name | Type | Columns |
|---|---|---|---|
| `locations` | `PRIMARY` | PK | `id` |
| `locations` | `uq_locations_name_country` | UNIQUE | `name, country_code` |
| `locations` | `ck_locations_latitude` / `ck_locations_longitude` | CHECK | `latitude` −90..90, `longitude` −180..180 |
| `weather_fetch_runs` | `PRIMARY` | PK | `id` |
| `weather_fetch_runs` | `ix_weather_fetch_runs_started` | INDEX | `started_at_utc` |
| `weather_fetch_attempts` | `PRIMARY` | PK | `id` |
| `weather_fetch_attempts` | `fk_weather_fetch_attempts_run` | FK → `weather_fetch_runs.id` | `run_id` |
| `weather_fetch_attempts` | `fk_weather_fetch_attempts_location` | FK → `locations.id` | `location_id` |
| `weather_fetch_attempts` | `ix_weather_fetch_attempts_location` | INDEX | `location_id, created_at_utc` |
| `weather_readings` | `PRIMARY` | PK | `id` |
| `weather_readings` | `uq_weather_reading` | UNIQUE | `location_id, reading_type, valid_at_utc, fetched_at_utc` |
| `weather_readings` | `ix_weather_lookup` | INDEX | `location_id, reading_type, valid_at_utc` |
| `weather_readings` | `fk_weather_readings_location` | FK → `locations.id` | `location_id` |
| `weather_readings` | `fk_weather_readings_run` | FK → `weather_fetch_runs.id` | `fetch_run_id` |
| `weather_readings` | `ck_weather_readings_humidity` | CHECK | `humidity_pct` 0..100 |

`schemaversions` (DbUp's own journal: `schemaversionid` PK, `scriptname`, `applied`) is not part of the
business model and is left out of the picture.

**Cardinality.** Every FK column is `NOT NULL`, so each attempt and each reading belongs to exactly one
location and one run (`||`); a location or run can have zero or many attempts/readings (`o{`).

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
