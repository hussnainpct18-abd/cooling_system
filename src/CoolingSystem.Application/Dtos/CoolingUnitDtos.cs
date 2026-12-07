using System.ComponentModel.DataAnnotations;
using CoolingSystem.Domain.Entities;

namespace CoolingSystem.Application.Dtos;

public record CoolingUnitDto(
    Guid Id,
    string Name,
    string? Location,
    double TargetTemperatureCelsius,
    bool IsActive,
    DateTime CreatedAtUtc)
{
    public static CoolingUnitDto From(CoolingUnit u) =>
        new(u.Id, u.Name, u.Location, u.TargetTemperatureCelsius, u.IsActive, u.CreatedAtUtc);
}

public record CreateCoolingUnitRequest(
    [Required, StringLength(100)] string Name,
    [StringLength(200)] string? Location,
    [Range(-50, 50)] double TargetTemperatureCelsius);

public record UpdateCoolingUnitRequest(
    [Required, StringLength(100)] string Name,
    [StringLength(200)] string? Location,
    [Range(-50, 50)] double TargetTemperatureCelsius,
    bool IsActive);
