using Dapper;
using MySqlConnector;
using StorageAlerts.Application.Weather;

namespace StorageAlerts.Infrastructure.Persistence;

/// <summary>
/// A lock shared by every process that uses the same MySQL server, built on MySQL's
/// GET_LOCK / RELEASE_LOCK. A MySQL lock belongs to ONE connection (session), so we keep one
/// dedicated connection open for as long as the lock is held. If the process crashes, the
/// connection dies and MySQL frees the lock automatically: it can never be stuck forever.
/// </summary>
public sealed class MySqlDistributedLock : IDistributedLock
{
    private readonly IDbConnectionFactory _connectionFactory;

    public MySqlDistributedLock(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IAsyncDisposable?> TryAcquireAsync(string lockName, CancellationToken ct)
    {
        var connection = await _connectionFactory.CreateConnectionAsync(ct);
        try
        {
            // Timeout 0 = do not wait. Returns 1 = we got it, 0 = someone else holds it.
            var acquired = await connection.ExecuteScalarAsync<int?>(
                new CommandDefinition("SELECT GET_LOCK(@Name, 0);", new { Name = lockName }, cancellationToken: ct));

            if (acquired == 1)
            {
                return new LockHandle(connection, lockName); // the handle now owns the connection
            }

            await connection.DisposeAsync();
            return null;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>Releases the lock and closes its connection when disposed ("await using").</summary>
    private sealed class LockHandle : IAsyncDisposable
    {
        private readonly MySqlConnection _connection;
        private readonly string _lockName;

        public LockHandle(MySqlConnection connection, string lockName)
        {
            _connection = connection;
            _lockName = lockName;
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await _connection.ExecuteAsync("SELECT RELEASE_LOCK(@Name);", new { Name = _lockName });
            }
            finally
            {
                await _connection.DisposeAsync();
            }
        }
    }
}
