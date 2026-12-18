using Dapper;
using MySqlConnector;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Products;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Infrastructure.Repositories;

/// <summary>Dapper implementation of <see cref="IProductRepository"/>.</summary>
public sealed class ProductRepository : IProductRepository
{
    private const string Columns = """
        SELECT id, name, unit, min_temp_c, max_temp_c, min_humidity_pct, max_humidity_pct, is_active,
               created_at_utc, updated_at_utc
        FROM products
        """;

    private const string InsertSql = """
        INSERT INTO products (name, unit, min_temp_c, max_temp_c, min_humidity_pct, max_humidity_pct, is_active,
                              created_at_utc)
        VALUES (@Name, @Unit, @MinTempC, @MaxTempC, @MinHumidityPct, @MaxHumidityPct, @IsActive, @CreatedAtUtc);
        SELECT LAST_INSERT_ID();
        """;

    private const string UpdateSql = """
        UPDATE products
        SET name = @Name, unit = @Unit, min_temp_c = @MinTempC, max_temp_c = @MaxTempC,
            min_humidity_pct = @MinHumidityPct, max_humidity_pct = @MaxHumidityPct, is_active = @IsActive,
            updated_at_utc = @UpdatedAtUtc
        WHERE id = @Id;
        """;

    private const string NameExistsSql = """
        SELECT EXISTS (SELECT 1 FROM products WHERE name = @Name AND (@ExcludeId IS NULL OR id <> @ExcludeId));
        """;

    private readonly IDbConnectionFactory _connectionFactory;

    public ProductRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<Product>> GetAllAsync(bool includeInactive, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return (await connection.QueryAsync<Product>(new CommandDefinition(
            Columns + "\nWHERE (@IncludeInactive OR is_active = TRUE)\nORDER BY name;",
            new { IncludeInactive = includeInactive }, cancellationToken: ct))).ToList();
    }

    public async Task<Product?> GetByIdAsync(int id, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<Product>(
            new CommandDefinition(Columns + "\nWHERE id = @Id;", new { Id = id }, cancellationToken: ct));
    }

    public async Task<bool> NameExistsAsync(string name, int? excludeId, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(NameExistsSql, new { Name = name, ExcludeId = excludeId }, cancellationToken: ct));
    }

    public async Task<int> CreateAsync(Product product, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        try
        {
            return await connection.ExecuteScalarAsync<int>(new CommandDefinition(InsertSql, product, cancellationToken: ct));
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            throw new DuplicateEntityException("Product name already exists.", ex);
        }
    }

    public async Task<bool> UpdateAsync(Product product, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        try
        {
            return await connection.ExecuteAsync(new CommandDefinition(UpdateSql, product, cancellationToken: ct)) > 0;
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            throw new DuplicateEntityException("Product name already exists.", ex);
        }
    }
}
