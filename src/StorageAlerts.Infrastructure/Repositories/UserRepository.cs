using Dapper;
using MySqlConnector;
using StorageAlerts.Application.Auth;
using StorageAlerts.Application.Common;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Infrastructure.Repositories;

/// <summary>Dapper implementation of <see cref="IUserRepository"/>. The role is stored as text (MySQL ENUM).</summary>
public sealed class UserRepository : IUserRepository
{
    private const string SelectColumns = """
        SELECT id, username, display_name, password_hash, role, is_active, created_at_utc
        FROM users
        """;

    private const string GetByUsernameSql = SelectColumns + " WHERE username = @Username;";
    private const string GetByIdSql = SelectColumns + " WHERE id = @Id;";
    private const string GetAllSql = SelectColumns + " ORDER BY username;";

    private const string InsertSql = """
        INSERT INTO users (username, display_name, password_hash, role, is_active, created_at_utc)
        VALUES (@Username, @DisplayName, @PasswordHash, @Role, @IsActive, @CreatedAtUtc);
        SELECT LAST_INSERT_ID();
        """;

    private const string UpdateSql = """
        UPDATE users SET display_name = @DisplayName, role = @Role, is_active = @IsActive
        WHERE id = @Id;
        """;

    private const string SetPasswordSql = "UPDATE users SET password_hash = @Hash WHERE id = @Id;";

    private const string AssignedRoomsSql =
        "SELECT room_id FROM user_room_assignments WHERE user_id = @UserId ORDER BY room_id;";

    private const string AllAssignmentsSql =
        "SELECT user_id, room_id FROM user_room_assignments ORDER BY user_id, room_id;";

    private const string DeleteAssignmentsSql = "DELETE FROM user_room_assignments WHERE user_id = @UserId;";

    private const string InsertAssignmentSql =
        "INSERT INTO user_room_assignments (user_id, room_id) VALUES (@UserId, @RoomId);";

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
        try
        {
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
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            throw new DuplicateEntityException("Username already exists.", ex);
        }
    }

    public async Task<IReadOnlyList<User>> GetAllAsync(CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return (await connection.QueryAsync<User>(new CommandDefinition(GetAllSql, cancellationToken: ct))).ToList();
    }

    public async Task<User?> GetByIdAsync(int id, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<User>(
            new CommandDefinition(GetByIdSql, new { Id = id }, cancellationToken: ct));
    }

    public async Task<bool> UpdateAsync(User user, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var affected = await connection.ExecuteAsync(new CommandDefinition(UpdateSql,
            new { user.Id, user.DisplayName, Role = user.Role.ToString(), user.IsActive }, cancellationToken: ct));
        return affected > 0;
    }

    public async Task<bool> SetPasswordHashAsync(int userId, string passwordHash, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var affected = await connection.ExecuteAsync(new CommandDefinition(SetPasswordSql,
            new { Id = userId, Hash = passwordHash }, cancellationToken: ct));
        return affected > 0;
    }

    public async Task<IReadOnlyList<int>> GetAssignedRoomIdsAsync(int userId, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<int>(
            new CommandDefinition(AssignedRoomsSql, new { UserId = userId }, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<IReadOnlyList<(int UserId, int RoomId)>> GetAllAssignmentsAsync(CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<AssignmentRow>(
            new CommandDefinition(AllAssignmentsSql, cancellationToken: ct));
        return rows.Select(r => (r.UserId, r.RoomId)).ToList();
    }

    public async Task ReplaceAssignmentsAsync(int userId, IReadOnlyCollection<int> roomIds, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(DeleteAssignmentsSql, new { UserId = userId },
            transaction, cancellationToken: ct));
        foreach (var roomId in roomIds.Distinct())
        {
            await connection.ExecuteAsync(new CommandDefinition(InsertAssignmentSql,
                new { UserId = userId, RoomId = roomId }, transaction, cancellationToken: ct));
        }
        await transaction.CommitAsync(ct);
    }

    private sealed class AssignmentRow
    {
        public int UserId { get; set; }
        public int RoomId { get; set; }
    }
}
