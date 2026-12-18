using FluentValidation;
using FluentValidation.Results;
using StorageAlerts.Application.Common;
using StorageAlerts.Domain.Entities;

namespace StorageAlerts.Application.Locations;

/// <summary>
/// Business logic for locations: validate input, check duplicates, call the repository,
/// and map entities to DTOs. It knows nothing about HTTP or MySQL.
/// </summary>
public class LocationService : ILocationService
{
    private readonly ILocationRepository _repository;
    private readonly IValidator<CreateLocationRequest> _createValidator;
    private readonly IValidator<UpdateLocationRequest> _updateValidator;

    // Dependencies arrive through the constructor (Dependency Injection),
    // which is also what lets the unit tests pass in a fake repository.
    public LocationService(
        ILocationRepository repository,
        IValidator<CreateLocationRequest> createValidator,
        IValidator<UpdateLocationRequest> updateValidator)
    {
        _repository = repository;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<IReadOnlyList<LocationResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var locations = await _repository.GetAllAsync(cancellationToken);
        return locations.Select(ToResponse).ToList();
    }

    public async Task<IReadOnlyList<LocationResponse>> GetAllIncludingInactiveAsync(
        CancellationToken cancellationToken = default)
    {
        var locations = await _repository.GetAllIncludingInactiveAsync(cancellationToken);
        return locations.Select(ToResponse).ToList();
    }

    public async Task<ServiceResult<LocationResponse>> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var location = await _repository.GetByIdAsync(id, cancellationToken);

        return location is null
            ? ServiceResult<LocationResponse>.NotFound(NotFoundMessage(id))
            : ServiceResult<LocationResponse>.Success(ToResponse(location));
    }

    public async Task<ServiceResult<LocationResponse>> CreateAsync(CreateLocationRequest request,
        CancellationToken cancellationToken = default)
    {
        // 1. Validate the input.
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ServiceResult<LocationResponse>.Invalid(ToErrorDictionary(validation));
        }

        // 2. Build the entity (normalised: trimmed name, upper-case country code).
        var location = new Location
        {
            Name = request.Name.Trim(),
            CountryCode = request.CountryCode.Trim().ToUpperInvariant(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            TimeZone = request.TimeZone.Trim(),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow // UTC rule: never DateTime.Now
        };

        // 3. Friendly duplicate check (fast path, gives a clear message).
        if (await _repository.ExistsByNameAsync(location.Name, location.CountryCode, null, cancellationToken))
        {
            return ServiceResult<LocationResponse>.Conflict(DuplicateMessage(location));
        }

        // 4. Insert. The UNIQUE constraint is the real guarantee: if two requests pass
        //    step 3 at the same moment, the second insert fails and we still return Conflict.
        try
        {
            location.Id = await _repository.CreateAsync(location, cancellationToken);
        }
        catch (DuplicateEntityException)
        {
            return ServiceResult<LocationResponse>.Conflict(DuplicateMessage(location));
        }

        return ServiceResult<LocationResponse>.Success(ToResponse(location));
    }

    public async Task<ServiceResult<LocationResponse>> UpdateAsync(int id, UpdateLocationRequest request,
        CancellationToken cancellationToken = default)
    {
        var validation = await _updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ServiceResult<LocationResponse>.Invalid(ToErrorDictionary(validation));
        }

        // Deactivated locations can be edited too (that is how they are reactivated: IsActive = true).
        var location = await _repository.GetByIdIncludingInactiveAsync(id, cancellationToken);
        if (location is null)
        {
            return ServiceResult<LocationResponse>.NotFound(NotFoundMessage(id));
        }

        if (request.IsActive == false && location.IsActive
            && await _repository.CountActiveRoomsAsync(id, cancellationToken) > 0)
        {
            return ServiceResult<LocationResponse>.Conflict(HasRoomsMessage(location));
        }

        location.IsActive = request.IsActive ?? location.IsActive;
        location.Name = request.Name.Trim();
        location.CountryCode = request.CountryCode.Trim().ToUpperInvariant();
        location.Latitude = request.Latitude;
        location.Longitude = request.Longitude;
        location.TimeZone = request.TimeZone.Trim();
        location.UpdatedAtUtc = DateTime.UtcNow;

        // excludeId = id, so renaming a location to its own current name is not a "duplicate".
        if (await _repository.ExistsByNameAsync(location.Name, location.CountryCode, id, cancellationToken))
        {
            return ServiceResult<LocationResponse>.Conflict(DuplicateMessage(location));
        }

        try
        {
            var updated = await _repository.UpdateAsync(location, cancellationToken);
            if (!updated)
            {
                // Someone soft-deleted it between our read and our update.
                return ServiceResult<LocationResponse>.NotFound(NotFoundMessage(id));
            }
        }
        catch (DuplicateEntityException)
        {
            return ServiceResult<LocationResponse>.Conflict(DuplicateMessage(location));
        }

        return ServiceResult<LocationResponse>.Success(ToResponse(location));
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        // A location with rooms in use cannot disappear: its rooms would lose their weather.
        var location = await _repository.GetByIdAsync(id, cancellationToken);
        if (location is not null && await _repository.CountActiveRoomsAsync(id, cancellationToken) > 0)
        {
            return ServiceResult.Conflict(HasRoomsMessage(location));
        }

        var deleted = await _repository.DeleteAsync(id, DateTime.UtcNow, cancellationToken);

        return deleted
            ? ServiceResult.Success()
            : ServiceResult.NotFound(NotFoundMessage(id));
    }

    // ---------- private helpers ----------

    private static LocationResponse ToResponse(Location l) => new(
        l.Id, l.Name, l.CountryCode, l.Latitude, l.Longitude, l.TimeZone,
        l.IsActive, l.CreatedAtUtc, l.UpdatedAtUtc);

    private static Dictionary<string, string[]> ToErrorDictionary(ValidationResult validation) =>
        validation.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

    private static string HasRoomsMessage(Location l) =>
        $"{l.Name} still has rooms. Deactivate or move its rooms first.";

    private static string NotFoundMessage(int id) => $"Location with id {id} was not found.";

    private static string DuplicateMessage(Location l) =>
        $"A location named '{l.Name}' already exists in country '{l.CountryCode}' (it may be deactivated).";
}
