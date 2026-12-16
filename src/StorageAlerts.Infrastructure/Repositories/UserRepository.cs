using Dapper;
using StorageAlerts.Application.Auth;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Infrastructure.Repositories;

/// <summary>Dapper implementation of <see cref="IUserRepository"/>. The role is stored as text (MySQL ENUM).</summary>
public sealed class UserRepository : IUserRepository
{
    private const string GetByUsernameSql = """
        SELECT id, username, display_name, password_hash, role, is_active, created_at_utc
        FROM users
        WHERE username = @Username;
        """;

    private const string InsertSql = """
        INSERT INTO users (username, display_name, password_hash, role, is_active, created_at_utc)
        VALUES (@Username, @DisplayName, @PasswordHash, @Role, @IsActive, @CreatedAtUtc);
        SELECT LAST_INSERT_ID();
        """;

    private readonly IDbConnectionFactory _connectionFactory;

    public UserRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<User?> GetByUsernameAsync(string username, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<User>(
            new CommandDefinition(GetByUsernameSql, new { Username = username }, cancellationToken: ct));
    }

    public async Task<int> CreateAsync(User user, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(InsertSql, new
        {
            user.Username,
            user.DisplayName,
            user.PasswordHash,
            Role = user.Role.ToString(),
            user.IsActive,
            user.CreatedAtUtc
        }, cancellationToken: ct));
    }
}
