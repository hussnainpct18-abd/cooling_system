using CoolingSystem.Application.Abstractions;
using CoolingSystem.Application.Dtos;
using CoolingSystem.Domain.Entities;

namespace CoolingSystem.Application.Services;

public class CoolingUnitService(ICoolingUnitRepository repository) : ICoolingUnitService
{
    public async Task<IReadOnlyList<CoolingUnitDto>> GetAllAsync(CancellationToken ct = default) =>
        (await repository.GetAllAsync(ct)).Select(CoolingUnitDto.From).ToList();

    public async Task<CoolingUnitDto?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await repository.GetByIdAsync(id, ct) is { } unit ? CoolingUnitDto.From(unit) : null;

    public async Task<CoolingUnitDto> CreateAsync(CreateCoolingUnitRequest request, CancellationToken ct = default)
    {
        var unit = new CoolingUnit
        {
            Name = request.Name,
            Location = request.Location,
            TargetTemperatureCelsius = request.TargetTemperatureCelsius
        };
        await repository.AddAsync(unit, ct);
        return CoolingUnitDto.From(unit);
    }

    public async Task<CoolingUnitDto?> UpdateAsync(Guid id, UpdateCoolingUnitRequest request, CancellationToken ct = default)
    {
        var unit = await repository.GetByIdAsync(id, ct);
        if (unit is null) return null;

        unit.Name = request.Name;
        unit.Location = request.Location;
        unit.TargetTemperatureCelsius = request.TargetTemperatureCelsius;
        unit.IsActive = request.IsActive;

        await repository.UpdateAsync(unit, ct);
        return CoolingUnitDto.From(unit);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken ct = default) =>
        repository.DeleteAsync(id, ct);
}
