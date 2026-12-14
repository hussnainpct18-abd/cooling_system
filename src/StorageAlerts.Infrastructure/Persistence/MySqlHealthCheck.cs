using Dapper;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace StorageAlerts.Infrastructure.Persistence;

/// <summary>Used by GET /health: the app is only "Healthy" if MySQL answers "SELECT 1".</summary>
public sealed class MySqlHealthCheck : IHealthCheck
{
    private readonly IDbConnectionFactory _connectionFactory;

    public MySqlHealthCheck(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            await connection.ExecuteScalarAsync<int>("SELECT 1;");
            return HealthCheckResult.Healthy("MySQL is reachable.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("MySQL is not reachable.", ex);
        }
    }
}
