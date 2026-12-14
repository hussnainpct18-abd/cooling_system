using MySqlConnector;

namespace StorageAlerts.Infrastructure.Persistence;

/// <summary>Creates database connections. Repositories ask this for a connection.</summary>
public interface IDbConnectionFactory
{
    /// <summary>Returns an OPEN connection. The caller must dispose it (use "await using").</summary>
    Task<MySqlConnection> CreateConnectionAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Default implementation. A new connection per operation is cheap because
/// MySqlConnector keeps a connection POOL behind the scenes.
/// </summary>
public sealed class DbConnectionFactory : IDbConnectionFactory
{
    private readonly string _connectionString;

    public DbConnectionFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<MySqlConnection> CreateConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
