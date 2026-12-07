using CoolingSystem.Domain.Entities;

namespace CoolingSystem.Application.Abstractions;

public interface ICoolingUnitRepository
{
    Task<IReadOnlyList<CoolingUnit>> GetAllAsync(CancellationToken ct = default);
    Task<CoolingUnit?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(CoolingUnit unit, CancellationToken ct = default);
    Task UpdateAsync(CoolingUnit unit, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
