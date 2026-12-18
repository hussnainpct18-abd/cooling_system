using FluentValidation;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Stock;
using StorageAlerts.Domain.Entities;

namespace StorageAlerts.Application.Products;

public interface IProductService
{
    Task<IReadOnlyList<ProductResponse>> GetAllAsync(bool includeInactive, CancellationToken ct);
    Task<ServiceResult<ProductResponse>> GetAsync(int id, CancellationToken ct);
    Task<ServiceResult<ProductResponse>> CreateAsync(ProductRequest request, CancellationToken ct);
    Task<ServiceResult<ProductResponse>> UpdateAsync(int id, ProductRequest request, CancellationToken ct);
    Task<ServiceResult> DeactivateAsync(int id, CancellationToken ct);
}

/// <summary>
/// Products and the conditions they need. Changing a product's range changes the effective requirement of
/// every room that holds it from the next evaluation on; past alerts keep their snapshot.
/// A product that is still in stock somewhere cannot be deactivated.
/// </summary>
public sealed class ProductService : IProductService
{
    private readonly IProductRepository _products;
    private readonly IStockRepository _stock;
    private readonly IValidator<ProductRequest> _validator;
    private readonly TimeProvider _clock;

    public ProductService(IProductRepository products, IStockRepository stock, IValidator<ProductRequest> validator,
        TimeProvider clock)
    {
        _products = products;
        _stock = stock;
        _validator = validator;
        _clock = clock;
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<ProductResponse>> GetAllAsync(bool includeInactive, CancellationToken ct)
    {
        var products = await _products.GetAllAsync(includeInactive, ct);
        var holdings = await HoldingsAsync(ct);
        return products.Select(p => ToResponse(p, holdings[p.Id])).ToList();
    }

    public async Task<ServiceResult<ProductResponse>> GetAsync(int id, CancellationToken ct)
    {
        var product = await _products.GetByIdAsync(id, ct);
        return product is null
            ? ServiceResult<ProductResponse>.NotFound(NotFound(id))
            : ServiceResult<ProductResponse>.Success(ToResponse(product, (await HoldingsAsync(ct))[id]));
    }

    public async Task<ServiceResult<ProductResponse>> CreateAsync(ProductRequest request, CancellationToken ct)
    {
        var validation = await _validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<ProductResponse>.Invalid(validation.ToErrorDictionary());
        }

        var product = new Product { IsActive = true, CreatedAtUtc = Now };
        Apply(product, request);
        if (await _products.NameExistsAsync(product.Name, null, ct))
        {
            return ServiceResult<ProductResponse>.Conflict(Duplicate(product.Name));
        }

        try
        {
            product.Id = await _products.CreateAsync(product, ct);
        }
        catch (DuplicateEntityException)
        {
            return ServiceResult<ProductResponse>.Conflict(Duplicate(product.Name));
        }

        return ServiceResult<ProductResponse>.Success(ToResponse(product, []));
    }

    public async Task<ServiceResult<ProductResponse>> UpdateAsync(int id, ProductRequest request, CancellationToken ct)
    {
        var validation = await _validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<ProductResponse>.Invalid(validation.ToErrorDictionary());
        }

        var product = await _products.GetByIdAsync(id, ct);
        if (product is null)
        {
            return ServiceResult<ProductResponse>.NotFound(NotFound(id));
        }

        var holdings = (await HoldingsAsync(ct))[id].ToList();
        if (request.IsActive == false && product.IsActive && holdings.Count > 0)
        {
            return ServiceResult<ProductResponse>.Conflict(StillInStock(product.Name, holdings));
        }

        Apply(product, request);
        product.IsActive = request.IsActive ?? product.IsActive;
        product.UpdatedAtUtc = Now;
        if (await _products.NameExistsAsync(product.Name, id, ct))
        {
            return ServiceResult<ProductResponse>.Conflict(Duplicate(product.Name));
        }

        try
        {
            await _products.UpdateAsync(product, ct);
        }
        catch (DuplicateEntityException)
        {
            return ServiceResult<ProductResponse>.Conflict(Duplicate(product.Name));
        }

        return ServiceResult<ProductResponse>.Success(ToResponse(product, holdings));
    }

    public async Task<ServiceResult> DeactivateAsync(int id, CancellationToken ct)
    {
        var product = await _products.GetByIdAsync(id, ct);
        if (product is null || !product.IsActive)
        {
            return ServiceResult.NotFound(NotFound(id));
        }

        var holdings = (await HoldingsAsync(ct))[id].ToList();
        if (holdings.Count > 0)
        {
            return ServiceResult.Conflict(StillInStock(product.Name, holdings));
        }

        product.IsActive = false;
        product.UpdatedAtUtc = Now;
        await _products.UpdateAsync(product, ct);
        return ServiceResult.Success();
    }

    /// <summary>Which rooms hold each product right now (key = product id).</summary>
    private async Task<ILookup<int, ProductHolding>> HoldingsAsync(CancellationToken ct) =>
        (await _stock.GetStockAsync(null, Now, ct))
        .ToLookup(s => s.ProductId, s => new ProductHolding(s.RoomId, s.RoomCode, s.RoomName, s.Quantity));

    private static void Apply(Product p, ProductRequest r)
    {
        p.Name = r.Name.Trim();
        p.Unit = r.Unit.Trim();
        p.MinTempC = r.MinTempC;
        p.MaxTempC = r.MaxTempC;
        p.MinHumidityPct = r.MinHumidityPct;
        p.MaxHumidityPct = r.MaxHumidityPct;
    }

    private static ProductResponse ToResponse(Product p, IEnumerable<ProductHolding> heldIn) => new(p.Id, p.Name,
        p.Unit, p.MinTempC, p.MaxTempC, p.MinHumidityPct, p.MaxHumidityPct, p.IsActive, heldIn.ToList(),
        p.CreatedAtUtc, p.UpdatedAtUtc);

    private static string NotFound(int id) => $"Product with id {id} was not found.";

    private static string Duplicate(string name) => $"A product named '{name}' already exists (it may be deactivated).";

    private static string StillInStock(string name, List<ProductHolding> holdings) =>
        $"{name} is still in stock in {string.Join(", ", holdings.Select(h => h.RoomCode))}. Record its stock OUT first.";
}
