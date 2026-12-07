namespace CoolingSystem.Domain.Entities;

public class CoolingUnit
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; set; }
    public string? Location { get; set; }
    public double TargetTemperatureCelsius { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;
}
