using DbUp;
using Microsoft.Extensions.Logging;
using MySqlConnector;

namespace StorageAlerts.Infrastructure.Persistence;

/// <summary>
/// Brings the database schema up to date on startup using DbUp.
/// DbUp runs every embedded Scripts/*.sql file that has not run before, in NAME order
/// (0001_..., 0002_..., ...), and records each one in the "schemaversions" table.
/// </summary>
public sealed class DatabaseMigrator
{
    private readonly string _connectionString;
    private readonly DatabaseOptions _options;
    private readonly ILogger<DatabaseMigrator> _logger;

    public DatabaseMigrator(string connectionString, DatabaseOptions options, ILogger<DatabaseMigrator> logger)
    {
        // DbUp writes DateTime.Now (a LOCAL time) into its own "schemaversions.applied" column.
        // Our app connection string says DateTimeKind=Utc, which makes MySqlConnector reject
        // Local times. So DbUp gets a copy of the connection string with that check relaxed.
        // Only DbUp's journal is affected; all application tables still follow the UTC rule.
        _connectionString = new MySqlConnectionStringBuilder(connectionString)
        {
            DateTimeKind = MySqlDateTimeKind.Unspecified
        }.ConnectionString;
        _options = options;
        _logger = logger;
    }

    /// <summary>Throws <see cref="InvalidOperationException"/> if the database cannot be migrated.</summary>
    public void Migrate()
    {
        WaitForDatabase();

        var upgrader = DeployChanges.To
            .MySqlDatabase(_connectionString)
            .WithScriptsEmbeddedInAssembly(
                typeof(DatabaseMigrator).Assembly,
                scriptName => scriptName.Contains(".Scripts.") && scriptName.EndsWith(".sql"))
            .LogToConsole()
            .Build();

        if (!upgrader.IsUpgradeRequired())
        {
            _logger.LogInformation("Database schema is up to date.");
            return;
        }

        var result = upgrader.PerformUpgrade();

        if (!result.Successful)
        {
            throw new InvalidOperationException(
                $"Database migration failed in script '{result.ErrorScript?.Name}': {result.Error.Message}",
                result.Error);
        }

        _logger.LogInformation("Database migrated successfully ({Count} script(s) applied).", result.Scripts.Count());
    }

    /// <summary>
    /// The MySQL container needs a few seconds after "docker compose up" before it accepts
    /// connections, so we retry instead of failing on the first attempt.
    /// </summary>
    private void WaitForDatabase()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                connection.Open();
                return;
            }
            // A wrong password will not fix itself, so we only retry "cannot reach server" style errors.
            catch (MySqlException ex) when (attempt < _options.MigrationMaxAttempts
                                            && ex.ErrorCode != MySqlErrorCode.AccessDenied)
            {
                _logger.LogWarning(
                    "Database not reachable yet (attempt {Attempt}/{Max}): {Message} Retrying in {Delay}s.",
                    attempt, _options.MigrationMaxAttempts, ex.Message, _options.MigrationRetryDelaySeconds);
                Thread.Sleep(TimeSpan.FromSeconds(_options.MigrationRetryDelaySeconds));
            }
            catch (MySqlException ex)
            {
                throw new InvalidOperationException(
                    $"Could not connect to MySQL (attempt {attempt}): {ex.Message} Check the connection string and that the database is running.", ex);
            }
        }
    }
}

/// <summary>Values from the "Database" section of appsettings.json.</summary>
public sealed class DatabaseOptions
{
    public int MigrationMaxAttempts { get; set; } = 10;
    public int MigrationRetryDelaySeconds { get; set; } = 3;
}
