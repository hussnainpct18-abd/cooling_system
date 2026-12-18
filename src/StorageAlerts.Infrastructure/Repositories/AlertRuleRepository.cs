using Dapper;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Infrastructure.Repositories;

/// <summary>Dapper implementation of <see cref="IAlertRuleRepository"/>.</summary>
public sealed class AlertRuleRepository : IAlertRuleRepository
{
    private const string AllSql = """
        SELECT r.code, r.name, r.description, r.family, r.source, r.severity, r.margin, r.lookahead_hours,
               r.is_active, r.sort_order, r.updated_at_utc, r.updated_by_user_id, u.display_name AS updated_by_name
        FROM alert_rules r
        LEFT JOIN users u ON u.id = r.updated_by_user_id
        ORDER BY r.sort_order;
        """;

    private const string UpdateSql = """
        UPDATE alert_rules
        SET severity = @Severity, margin = @Margin, lookahead_hours = @LookaheadHours, is_active = @IsActive,
            updated_at_utc = @UpdatedAtUtc, updated_by_user_id = @UpdatedByUserId
        WHERE code = @Code;
        """;

    private readonly IDbConnectionFactory _connectionFactory;

    public AlertRuleRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<(AlertRule Rule, string? UpdatedByName)>> GetAllAsync(CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<Row>(new CommandDefinition(AllSql, cancellationToken: ct));
        return rows.Select(r => (r.ToRule(), r.UpdatedByName)).ToList();
    }

    public async Task<bool> UpdateAsync(AlertRule rule, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.ExecuteAsync(new CommandDefinition(UpdateSql, new
        {
            rule.Code,
            Severity = rule.Severity.ToString(),
            rule.Margin,
            rule.LookaheadHours,
            rule.IsActive,
            rule.UpdatedAtUtc,
            rule.UpdatedByUserId
        }, cancellationToken: ct)) > 0;
    }

    private sealed class Row
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public ConditionFamily Family { get; set; }
        public RuleSource Source { get; set; }
        public AlertSeverity Severity { get; set; }
        public decimal? Margin { get; set; }
        public int? LookaheadHours { get; set; }
        public bool IsActive { get; set; }
        public int SortOrder { get; set; }
        public DateTime? UpdatedAtUtc { get; set; }
        public int? UpdatedByUserId { get; set; }
        public string? UpdatedByName { get; set; }

        public AlertRule ToRule() => new()
        {
            Code = Code, Name = Name, Description = Description, Family = Family, Source = Source,
            Severity = Severity, Margin = Margin, LookaheadHours = LookaheadHours, IsActive = IsActive,
            SortOrder = SortOrder, UpdatedAtUtc = UpdatedAtUtc, UpdatedByUserId = UpdatedByUserId
        };
    }
}
