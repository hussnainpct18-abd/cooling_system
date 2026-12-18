using NSubstitute;
using StorageAlerts.Application.Auth;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Products;
using StorageAlerts.Application.Rooms;
using StorageAlerts.Application.Stock;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Tests.Stock;

/// <summary>Recording stock movements: who may, and that stock never goes below zero.</summary>
public class StockServiceTests
{
    private readonly IStockRepository _stock = Substitute.For<IStockRepository>();
    private readonly IProductRepository _products = Substitute.For<IProductRepository>();
    private readonly IRoomRepository _rooms = Substitute.For<IRoomRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();

    private static readonly Actor Operator = new(3, UserRole.RoomOperator);
    private static readonly Actor Manager = new(2, UserRole.RegionalManager);

    public StockServiceTests()
    {
        _rooms.GetAsync(1, Arg.Any<CancellationToken>()).Returns(new RoomRecord(
            new Room { Id = 1, Code = "KHI-01", Name = "Chilled dairy", Status = RoomStatus.Active, IsActive = true },
            "Karachi", "Asia/Karachi", 0, 0));
        _products.GetByIdAsync(5, Arg.Any<CancellationToken>())
            .Returns(new Product { Id = 5, Name = "Milk", Unit = "litre", IsActive = true });
    }

    private StockService CreateService() => new(_stock, _products, new RoomAccess(_rooms, _users),
        new RecordMovementRequestValidator(), new StockMovementQueryValidator(), TimeProvider.System);

    private static RecordMovementRequest Out(decimal quantity) =>
        new() { ProductId = 5, Direction = StockDirection.Out, Quantity = quantity };

    [Fact]
    public async Task Out_MoreThanInStock_IsRefusedWith422Message()
    {
        _stock.RecordAsync(default!, default).ReturnsForAnyArgs(new RecordMovementResult(false, 0, 40, 40));

        var result = await CreateService().RecordAsync(1, Out(50), Manager, CancellationToken.None);

        Assert.Equal(ResultStatus.BusinessRuleViolated, result.Status);
        Assert.Contains("Only 40 litre of Milk in room KHI-01", result.Error);
    }

    [Fact]
    public async Task Operator_NotAssignedToTheRoom_IsForbidden_AndNothingIsSaved()
    {
        _users.GetAssignedRoomIdsAsync(3, Arg.Any<CancellationToken>()).Returns([2]);

        var result = await CreateService().RecordAsync(1, Out(1), Operator, CancellationToken.None);

        Assert.Equal(ResultStatus.Forbidden, result.Status);
        await _stock.DidNotReceiveWithAnyArgs().RecordAsync(default!, default);
    }

    [Fact]
    public async Task In_ToARoomInMaintenance_IsRefused()
    {
        _rooms.GetAsync(1, Arg.Any<CancellationToken>()).Returns(new RoomRecord(
            new Room { Id = 1, Code = "KHI-01", Status = RoomStatus.Maintenance, IsActive = true },
            "Karachi", "Asia/Karachi", 0, 0));

        var result = await CreateService().RecordAsync(1,
            new RecordMovementRequest { ProductId = 5, Direction = StockDirection.In, Quantity = 10 }, Manager,
            CancellationToken.None);

        Assert.Equal(ResultStatus.BusinessRuleViolated, result.Status);
    }

    [Fact]
    public async Task ZeroQuantity_IsAValidationError()
    {
        var result = await CreateService().RecordAsync(1, Out(0), Manager, CancellationToken.None);

        Assert.Equal(ResultStatus.ValidationFailed, result.Status);
        Assert.Contains("Quantity", result.ValidationErrors.Keys);
    }

    [Fact]
    public async Task AsOfInTheFuture_IsAValidationError()
    {
        var result = await CreateService().GetStockAsync(1, DateTime.UtcNow.AddDays(1), Manager, CancellationToken.None);

        Assert.Equal(ResultStatus.ValidationFailed, result.Status);
    }
}
