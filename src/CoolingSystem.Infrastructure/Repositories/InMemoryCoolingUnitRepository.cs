using System.Collections.Concurrent;
using CoolingSystem.Application.Abstractions;
using CoolingSystem.Domain.Entities;

namespace CoolingSystem.Infrastructure.Repositories;

/// <summary>
/// Placeholder store so the API runs out of the box. Swap for an EF Core implementation later.
/// </summary>
public class InMemoryCoolingUnitRepository : ICoolingUnitRepository
{
    private readonly ConcurrentDictionary<Guid, CoolingUnit> _units = new();

    public Task<IReadOnlyList<CoolingUnit>> GetAllAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CoolingUnit>>(_units.Values.OrderBy(u => u.CreatedAtUtc).ToList());

    public Task<CoolingUnit?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_units.GetValueOrDefault(id));

    public Task AddAsync(CoolingUnit unit, CancellationToken ct = default)
    {
        _units[unit.Id] = unit;
        return Task.CompletedTask;
    }

    public Task UpdateAsync(CoolingUnit unit, CancellationToken ct = default)
    {
        _units[unit.Id] = unit;
        return Task.CompletedTask;
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_units.TryRemove(id, out _));
}
