using StorageAlerts.Domain.Entities;

namespace StorageAlerts.Application.Locations;

/// <summary>
/// What the Application layer needs from storage. It is DEFINED here but IMPLEMENTED in
/// Infrastructure (with Dapper). This is the Dependency Inversion Principle: business code
/// depends on an interface, not on MySQL.
/// </summary>
public interface ILocationRepository
{
    /// <summary>All active locations, ordered by name.</summary>
    Task<IReadOnlyList<Location>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>One active location, or null if it does not exist or was soft-deleted.</summary>
    Task<Location?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Every location, deactivated ones too (Master data screen).</summary>
    Task<IReadOnlyList<Location>> GetAllIncludingInactiveAsync(CancellationToken cancellationToken = default);

    /// <summary>One location, also when deactivated (so it can be edited and reactivated).</summary>
    Task<Location?> GetByIdIncludingInactiveAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>How many rooms of this location are not deactivated.</summary>
    Task<int> CountActiveRoomsAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Inserts the location and returns its new id.</summary>
    /// <exception cref="Common.DuplicateEntityException">Name + country already exists.</exception>
    Task<int> CreateAsync(Location location, CancellationToken cancellationToken = default);

    /// <summary>Updates an active location. Returns false if no active row has that id.</summary>
    /// <exception cref="Common.DuplicateEntityException">Name + country already exists.</exception>
    Task<bool> UpdateAsync(Location location, CancellationToken cancellationToken = default);

    /// <summary>Soft delete (is_active = false). Returns false if no active row has that id.</summary>
    Task<bool> DeleteAsync(int id, DateTime deletedAtUtc, CancellationToken cancellationToken = default);

    /// <summary>
    /// True if a location (active OR inactive) already uses this name + country.
    /// <paramref name="excludeId"/> skips one row, used when updating that same row.
    /// </summary>
    Task<bool> ExistsByNameAsync(string name, string countryCode, int? excludeId = null,
        CancellationToken cancellationToken = default);
}
