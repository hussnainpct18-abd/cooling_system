using StorageAlerts.Domain.Entities;

namespace StorageAlerts.Application.Products;

public interface IProductRepository
{
    /// <summary>Products ordered by name; deactivated ones only when asked.</summary>
    Task<IReadOnlyList<Product>> GetAllAsync(bool includeInactive, CancellationToken ct);

    /// <summary>One product, also when deactivated.</summary>
    Task<Product?> GetByIdAsync(int id, CancellationToken ct);

    /// <summary>True if another product (active or not) has this name.</summary>
    Task<bool> NameExistsAsync(string name, int? excludeId, CancellationToken ct);

    /// <summary>Throws DuplicateEntityException on a duplicate name.</summary>
    Task<int> CreateAsync(Product product, CancellationToken ct);

    /// <summary>Updates the fields and the active flag. Throws DuplicateEntityException on a duplicate name.</summary>
    Task<bool> UpdateAsync(Product product, CancellationToken ct);
}
