using MySqlConnector;

namespace StorageAlerts.Infrastructure.Persistence;

/// <summary>
/// Knows which database errors mean "MySQL is unavailable right now". Lives in Infrastructure so the
/// Api project never has to know MySQL error codes: it only asks <see cref="IsUnavailable"/>.
/// </summary>
public static class DatabaseErrors
{
    /// <summary>
    /// True for problems that should fix themselves (server down, network, timeouts), so the client
    /// should try again later (HTTP 503). False for real bugs (bad SQL, constraint errors).
    /// </summary>
    public static bool IsUnavailable(Exception exception) => exception switch
    {
        MySqlException { ErrorCode: MySqlErrorCode.UnableToConnectToHost } => true, // server down / wrong port
        MySqlException { ErrorCode: MySqlErrorCode.CommandTimeoutExpired } => true, // query took too long
        MySqlException { IsTransient: true } => true,                              // e.g. deadlock, lost connection
        TimeoutException => true,
        _ => false
    };
}
