using StorageAlerts.Application.Common;

namespace StorageAlerts.Application.Locations;

/// <summary>The use cases for locations. Controllers only ever talk to this interface.</summary>
public interface ILocationService
{
    Task<IReadOnlyList<LocationResponse>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Every location including deactivated ones.</summary>
    Task<IReadOnlyList<LocationResponse>> GetAllIncludingInactiveAsync(CancellationToken cancellationToken = default);

    Task<ServiceResult<LocationResponse>> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<ServiceResult<LocationResponse>> CreateAsync(CreateLocationRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<LocationResponse>> UpdateAsync(int id, UpdateLocationRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> DeleteAsync(int id, CancellationToken cancellationToken = default);
}
