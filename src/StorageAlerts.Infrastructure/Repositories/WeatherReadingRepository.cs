using Dapper;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Weather;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Infrastructure.Repositories;

/// <summary>
/// Dapper implementation of <see cref="IWeatherReadingRepository"/>. Readings are append-only:
/// there is deliberately NO update or delete method here.
/// Enums are written as text (.ToString()) because the columns are MySQL ENUMs of names;
/// Dapper turns the text back into the C# enum when reading.
/// </summary>
public sealed class WeatherReadingRepository : IWeatherReadingRepository
{
    private const string SelectColumns = """
        SELECT id, location_id, fetch_run_id, reading_type, valid_at_utc, fetched_at_utc,
               temperature_c, humidity_pct, source
        FROM weather_readings
        """;

    // INSERT IGNORE: a row that would break uq_weather_reading is skipped instead of failing,
    // so repeating the same batch can never create duplicates.
    private const string InsertSql = """
        INSERT IGNORE INTO weather_readings
            (location_id, fetch_run_id, reading_type, valid_at_utc, fetched_at_utc, temperature_c, humidity_pct, source)
        VALUES
            (@LocationId, @FetchRunId, @ReadingType, @ValidAtUtc, @FetchedAtUtc, @TemperatureC, @HumidityPct, @Source);
        """;

    // Plain INSERT (not IGNORE): the demo tool needs the new id, and fetched_at_utc = now is always new.
    private const string InsertOneSql = """
        INSERT INTO weather_readings
            (location_id, fetch_run_id, reading_type, valid_at_utc, fetched_at_utc, temperature_c, humidity_pct, source)
        VALUES
            (@LocationId, @FetchRunId, @ReadingType, @ValidAtUtc, @FetchedAtUtc, @TemperatureC, @HumidityPct, @Source);
        SELECT LAST_INSERT_ID();
        """;

    private const string ByIdSql = SelectColumns + """

        WHERE id = @Id;
        """;

    // "@X IS NULL OR ..." makes every filter optional with ONE fixed, parameterised SQL text.
    private const string SearchWhere = """

        WHERE (@LocationId IS NULL OR location_id = @LocationId)
          AND (@ReadingType IS NULL OR reading_type = @ReadingType)
          AND (@FromUtc IS NULL OR valid_at_utc >= @FromUtc)
          AND (@ToUtc IS NULL OR valid_at_utc <= @ToUtc)
        """;

    private const string SearchSql = SelectColumns + SearchWhere + """

        ORDER BY valid_at_utc DESC, id DESC
        LIMIT @PageSize OFFSET @Offset;
        SELECT COUNT(*) FROM weather_readings
        """ + SearchWhere + ";";

    private const string LatestObservationSql = SelectColumns + """

        WHERE location_id = @LocationId AND reading_type = 'Observation'
        ORDER BY fetched_at_utc DESC, id DESC
        LIMIT 1;
        """;

    // Forecast rows from the newest download only (older downloads stay stored for audit).
    private const string LatestForecastSql = SelectColumns + """

        WHERE location_id = @LocationId
          AND reading_type = 'Forecast'
          AND valid_at_utc >= @FromUtc
          AND fetched_at_utc = (SELECT MAX(fetched_at_utc) FROM weather_readings
                                WHERE location_id = @LocationId AND reading_type = 'Forecast')
        ORDER BY valid_at_utc;
        """;

    private readonly IDbConnectionFactory _connectionFactory;

    public WeatherReadingRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<int> AddReadingsAsync(IReadOnlyList<WeatherReading> readings, CancellationToken ct)
    {
        if (readings.Count == 0)
        {
            return 0;
        }

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        // Passing a LIST makes Dapper run the INSERT once per item, all inside our transaction.
        var rows = readings.Select(r => new
        {
            r.LocationId,
            r.FetchRunId,
            ReadingType = r.ReadingType.ToString(),
            r.ValidAtUtc,
            r.FetchedAtUtc,
            r.TemperatureC,
            r.HumidityPct,
            r.Source
        });

        var inserted = await connection.ExecuteAsync(
            new CommandDefinition(InsertSql, rows, transaction, cancellationToken: ct));

        // All or nothing: if anything above threw, the transaction is rolled back on dispose.
        await transaction.CommitAsync(ct);
        return inserted;
    }

    public async Task<long> AddReadingAsync(WeatherReading reading, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<long>(new CommandDefinition(InsertOneSql, new
        {
            reading.LocationId,
            reading.FetchRunId,
            ReadingType = reading.ReadingType.ToString(),
            reading.ValidAtUtc,
            reading.FetchedAtUtc,
            reading.TemperatureC,
            reading.HumidityPct,
            reading.Source
        }, cancellationToken: ct));
    }

    public async Task<WeatherReading?> GetByIdAsync(long id, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<WeatherReading>(
            new CommandDefinition(ByIdSql, new { Id = id }, cancellationToken: ct));
    }

    public async Task<PagedResult<WeatherReading>> SearchAsync(WeatherReadingQuery query, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var parameters = new
        {
            query.LocationId,
            ReadingType = query.Type?.ToString(),
            query.FromUtc,
            query.ToUtc,
            query.PageSize,
            Offset = query.GetOffset()
        };

        // Two statements, one round trip: the page of rows, then the total count.
        await using var results = await connection.QueryMultipleAsync(
            new CommandDefinition(SearchSql, parameters, cancellationToken: ct));
        var items = (await results.ReadAsync<WeatherReading>()).ToList();
        var total = await results.ReadSingleAsync<long>();

        return new PagedResult<WeatherReading>(items, query.Page, query.PageSize, total);
    }

    public async Task<WeatherReading?> GetLatestObservationAsync(int locationId, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<WeatherReading>(
            new CommandDefinition(LatestObservationSql, new { LocationId = locationId }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<WeatherReading>> GetLatestForecastAsync(int locationId, DateTime fromUtc,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<WeatherReading>(
            new CommandDefinition(LatestForecastSql, new { LocationId = locationId, FromUtc = fromUtc },
                cancellationToken: ct));
        return rows.ToList();
    }
}
