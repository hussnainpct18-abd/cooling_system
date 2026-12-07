using CoolingSystem.Application.Dtos;

namespace CoolingSystem.Application.Services;

public interface ICoolingUnitService
{
    Task<IReadOnlyList<CoolingUnitDto>> GetAllAsync(CancellationToken ct = default);
    Task<CoolingUnitDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<CoolingUnitDto> CreateAsync(CreateCoolingUnitRequest request, CancellationToken ct = default);
    Task<CoolingUnitDto?> UpdateAsync(Guid id, UpdateCoolingUnitRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
