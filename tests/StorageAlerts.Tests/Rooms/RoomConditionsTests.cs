using StorageAlerts.Application.Rooms;
using StorageAlerts.Domain.Entities;

namespace StorageAlerts.Tests.Rooms;

/// <summary>Effective requirement, conflicts and outside limits: the core calculation of Part 3.</summary>
public class RoomConditionsTests
{
    private static readonly Room Chilled = new()
    {
        Id = 1, Code = "KHI-01", Name = "Chilled dairy", CoolingCapacityC = 30, HeatingCapacityC = 5,
        DehumidifyCapacityPct = 10
    };

    private static readonly RoomRequirement Needs = new()
        { Id = 11, RoomId = 1, MinTempC = 0, MaxTempC = 10, MinHumidityPct = 0, MaxHumidityPct = 85 };

    private static readonly StockedProduct Milk = new(1, "Milk", 2, 8, 0, 100);
    private static readonly StockedProduct Bananas = new(3, "Bananas", 13, 15, 85, 95);

    [Fact]
    public void EmptyRoom_UsesTheRoomRequirement_AndTheThreeLimits()
    {
        var c = RoomConditions.Calculate(Chilled, Needs, []);

        Assert.Equal(0m, c.MinTemp.Value);
        Assert.Null(c.MinTemp.ProductId);
        Assert.Equal(40m, c.HeatLimitC);      // 10 + 30
        Assert.Equal(-5m, c.ColdLimitC);      // 0 - 5
        Assert.Equal(95m, c.HumidityLimitPct); // 85 + 10
        Assert.Empty(c.StricterProducts);
        Assert.Empty(c.Conflicts);
        Assert.Equal("Heat limit 40°C = max 10°C (room requirement) + cooling capacity 30°C.", c.HeatFormula);
    }

    [Fact]
    public void Product_MakesTheRangeStricter_AndIsNamed()
    {
        var c = RoomConditions.Calculate(Chilled, Needs, [Milk]);

        Assert.Equal(2m, c.MinTemp.Value);
        Assert.Equal(8m, c.MaxTemp.Value);
        Assert.Equal(1, c.MaxTemp.ProductId);
        Assert.Equal(38m, c.HeatLimitC); // 8 + 30
        Assert.Equal(-3m, c.ColdLimitC); // 2 - 5
        Assert.Equal("Milk", Assert.Single(c.StricterProducts).Name);
        Assert.Contains("(Milk)", c.HeatFormula);
    }

    [Fact]
    public void Tie_KeepsTheRoomRequirementAsSource()
    {
        var sameAsRoom = new StockedProduct(9, "Same", 0, 10, 0, 85);

        var c = RoomConditions.Calculate(Chilled, Needs, [sameAsRoom]);

        Assert.Null(c.MaxTemp.ProductId);
        Assert.Empty(c.StricterProducts);
    }

    [Fact]
    public void ProductsThatDoNotOverlap_AreAConflict_WithBothNames()
    {
        var c = RoomConditions.Calculate(Chilled,
            new RoomRequirement { Id = 12, MinTempC = 0, MaxTempC = 20, MinHumidityPct = 0, MaxHumidityPct = 100 },
            [Milk, Bananas]);

        var conflict = Assert.Single(c.Conflicts, x => x.Measure == "Temperature");
        Assert.Equal("Bananas", conflict.NeedsMore.Name);
        Assert.Equal("Milk", conflict.NeedsLess.Name);
        Assert.StartsWith("These products can't be stored together: Milk needs 2..8°C, Bananas needs 13..15°C", conflict.Message);
    }

    [Fact]
    public void ProductOutsideTheRoomRequirement_IsAConflictWithTheRoom()
    {
        // Bananas need at least 13 °C, the room allows at most 10 °C.
        var c = RoomConditions.Calculate(Chilled, Needs, [Bananas]);

        var conflict = Assert.Single(c.Conflicts, x => x.Measure == "Temperature");
        Assert.Contains("but the room requirement is", conflict.Message);
    }
}
