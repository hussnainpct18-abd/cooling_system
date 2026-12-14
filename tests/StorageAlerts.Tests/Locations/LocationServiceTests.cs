using NSubstitute;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Locations;
using StorageAlerts.Domain.Entities;

namespace StorageAlerts.Tests.Locations;

/// <summary>
/// Unit tests for LocationService. The repository is a FAKE (NSubstitute), so these tests
/// need no database: they only check the business logic in the service.
/// Pattern: Arrange (set up) - Act (call the method) - Assert (check the result).
/// </summary>
public class LocationServiceTests
{
    private readonly ILocationRepository _repository = Substitute.For<ILocationRepository>();
    private readonly LocationService _service;

    public LocationServiceTests()
    {
        _service = new LocationService(
            _repository,
            new CreateLocationRequestValidator(),
            new UpdateLocationRequestValidator());
    }

    private static CreateLocationRequest ValidRequest() => new()
    {
        Name = "Multan",
        CountryCode = "pk",
        Latitude = 30.1575m,
        Longitude = 71.5249m,
        TimeZone = "Asia/Karachi"
    };

    [Fact]
    public async Task CreateAsync_ValidRequest_ReturnsSuccessWithNewId()
    {
        // Arrange
        _repository.ExistsByNameAsync("Multan", "PK", null, Arg.Any<CancellationToken>()).Returns(false);
        _repository.CreateAsync(Arg.Any<Location>(), Arg.Any<CancellationToken>()).Returns(42);

        // Act
        var result = await _service.CreateAsync(ValidRequest());

        // Assert
        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal(42, result.Value!.Id);
        Assert.Equal("PK", result.Value.CountryCode); // normalised to upper case
        Assert.Equal(DateTimeKind.Utc, result.Value.CreatedAtUtc.Kind);
    }

    [Fact]
    public async Task CreateAsync_DuplicateName_ReturnsConflictAndDoesNotInsert()
    {
        _repository.ExistsByNameAsync("Multan", "PK", null, Arg.Any<CancellationToken>()).Returns(true);

        var result = await _service.CreateAsync(ValidRequest());

        Assert.Equal(ResultStatus.Conflict, result.Status);
        await _repository.DidNotReceive().CreateAsync(Arg.Any<Location>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateAsync_DatabaseReportsDuplicate_ReturnsConflict()
    {
        // Simulates the race: two requests pass the Exists check, the DB rejects the second.
        _repository.ExistsByNameAsync(default!, default!).ReturnsForAnyArgs(false);
        _repository.CreateAsync(Arg.Any<Location>(), Arg.Any<CancellationToken>())
            .Returns<int>(_ => throw new DuplicateEntityException("duplicate"));

        var result = await _service.CreateAsync(ValidRequest());

        Assert.Equal(ResultStatus.Conflict, result.Status);
    }

    [Fact]
    public async Task CreateAsync_InvalidRequest_ReturnsFieldErrors()
    {
        var request = ValidRequest() with { Name = "", Latitude = 120m, TimeZone = "Mars/Olympus" };

        var result = await _service.CreateAsync(request);

        Assert.Equal(ResultStatus.ValidationFailed, result.Status);
        Assert.Contains("Name", result.ValidationErrors.Keys);
        Assert.Contains("Latitude", result.ValidationErrors.Keys);
        Assert.Contains("TimeZone", result.ValidationErrors.Keys);
        await _repository.DidNotReceiveWithAnyArgs().CreateAsync(default!, default);
    }

    [Fact]
    public async Task GetByIdAsync_UnknownId_ReturnsNotFound()
    {
        _repository.GetByIdAsync(99, Arg.Any<CancellationToken>()).Returns((Location?)null);

        var result = await _service.GetByIdAsync(99);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }
}
