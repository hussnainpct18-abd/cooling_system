using CoolingSystem.Application.Dtos;
using CoolingSystem.Application.Services;
using CoolingSystem.Infrastructure.Repositories;

namespace CoolingSystem.Tests.Services;

public class CoolingUnitServiceTests
{
    private readonly CoolingUnitService _service = new(new InMemoryCoolingUnitRepository());

    [Fact]
    public async Task Create_then_GetById_returns_the_unit()
    {
        var created = await _service.CreateAsync(new CreateCoolingUnitRequest("Chiller A", "Room 1", 18));

        var fetched = await _service.GetByIdAsync(created.Id);

        Assert.NotNull(fetched);
        Assert.Equal("Chiller A", fetched.Name);
        Assert.True(fetched.IsActive);
    }

    [Fact]
    public async Task Update_missing_unit_returns_null()
    {
        var result = await _service.UpdateAsync(Guid.NewGuid(), new UpdateCoolingUnitRequest("X", null, 20, false));

        Assert.Null(result);
    }

    [Fact]
    public async Task Delete_removes_the_unit()
    {
        var created = await _service.CreateAsync(new CreateCoolingUnitRequest("Chiller B", null, 16));

        Assert.True(await _service.DeleteAsync(created.Id));
        Assert.Null(await _service.GetByIdAsync(created.Id));
    }
}
