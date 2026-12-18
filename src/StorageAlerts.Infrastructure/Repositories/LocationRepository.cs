using Dapper;
using MySqlConnector;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Locations;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Infrastructure.Repositories;

/// <summary>
/// Dapper implementation of <see cref="ILocationRepository"/>.
/// Every query is PARAMETERISED (@Name, @Id, ...): values are sent separately from the SQL
/// text, which prevents SQL injection. snake_case columns map to PascalCase properties
/// because DependencyInjection.cs sets Dapper's MatchNamesWithUnderscores = true.
/// </summary>
public sealed class LocationRepository : ILocationRepository
{
    private const string SelectColumns = """
        SELECT id, name, country_code, latitude, longitude, time_zone,
               is_active, created_at_utc, updated_at_utc
        FROM locations
        """;

    private const string GetAllSql = SelectColumns + """

        WHERE is_active = TRUE
        ORDER BY name;
        """;

    private const string GetAllIncludingInactiveSql = SelectColumns + " ORDER BY name;";

    private const string GetByIdIncludingInactiveSql = SelectColumns + " WHERE id = @Id;";

    private const string CountActiveRoomsSql =
        "SELECT COUNT(*) FROM rooms WHERE location_id = @Id AND is_active = TRUE;";

    private const string GetByIdSql = SelectColumns + """

        WHERE id = @Id AND is_active = TRUE;
        """;

    // MySQL has no "RETURNING", so we insert and then ask for LAST_INSERT_ID()
    // in the same command (same connection, so it is our row's id).
    private const string InsertSql = """
        INSERT INTO locations (name, country_code, latitude, longitude, time_zone, is_active, created_at_utc)
        VALUES (@Name, @CountryCode, @Latitude, @Longitude, @TimeZone, @IsActive, @CreatedAtUtc);
        SELECT LAST_INSERT_ID();
        """;

    private const string UpdateSql = """
        UPDATE locations
        SET name = @Name,
            country_code = @CountryCode,
            latitude = @Latitude,
            longitude = @Longitude,
            time_zone = @TimeZone,
            is_active = @IsActive,
            updated_at_utc = @UpdatedAtUtc
        WHERE id = @Id;
        """;

    private const string SoftDeleteSql = """
        UPDATE locations
        SET is_active = FALSE,
            updated_at_utc = @DeletedAtUtc
        WHERE id = @Id AND is_active = TRUE;
        """;

    // Checks ALL rows (active or not) because the UNIQUE constraint also covers all rows.
    private const string ExistsByNameSql = """
        SELECT EXISTS (
            SELECT 1 FROM locations
            WHERE name = @Name
              AND country_code = @CountryCode
              AND (@ExcludeId IS NULL OR id <> @ExcludeId)
        );
        """;

    private readonly IDbConnectionFactory _connectionFactory;

    public LocationRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<Location>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<Location>(
            new CommandDefinition(GetAllSql, cancellationToken: cancellationToken));
        return rows.ToList();
    }

    public async Task<Location?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Location>(
            new CommandDefinition(GetByIdSql, new { Id = id }, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<Location>> GetAllIncludingInactiveAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<Location>(
            new CommandDefinition(GetAllIncludingInactiveSql, cancellationToken: cancellationToken));
        return rows.ToList();
    }

    public async Task<Location?> GetByIdIncludingInactiveAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Location>(
            new CommandDefinition(GetByIdIncludingInactiveSql, new { Id = id }, cancellationToken: cancellationToken));
    }

    public async Task<int> CountActiveRoomsAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(CountActiveRoomsSql, new { Id = id }, cancellationToken: cancellationToken));
    }

    public async Task<int> CreateAsync(Location location, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
        try
        {
            // Dapper reads @Name, @CountryCode, ... from the matching properties of "location".
            return await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(InsertSql, location, cancellationToken: cancellationToken));
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry) // error 1062
        {
            throw new DuplicateEntityException("Location name + country code already exists.", ex);
        }
    }

    public async Task<bool> UpdateAsync(Location location, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
        try
        {
            var affectedRows = await connection.ExecuteAsync(
                new CommandDefinition(UpdateSql, location, cancellationToken: cancellationToken));
            return affectedRows > 0;
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            throw new DuplicateEntityException("Location name + country code already exists.", ex);
        }
    }

    public async Task<bool> DeleteAsync(int id, DateTime deletedAtUtc, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
        var affectedRows = await connection.ExecuteAsync(
            new CommandDefinition(SoftDeleteSql, new { Id = id, DeletedAtUtc = deletedAtUtc },
                cancellationToken: cancellationToken));
        return affectedRows > 0;
    }

    public async Task<bool> ExistsByNameAsync(string name, string countryCode, int? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(ExistsByNameSql,
                new { Name = name, CountryCode = countryCode, ExcludeId = excludeId },
                cancellationToken: cancellationToken));
    }
}
