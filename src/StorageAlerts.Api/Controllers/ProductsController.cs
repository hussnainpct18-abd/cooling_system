using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StorageAlerts.Application.Products;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Api.Controllers;

/// <summary>Products and the conditions they need. Reading: any logged-in user. Writing: Administrator.</summary>
[Route("api/products")]
public class ProductsController : ApiControllerBase
{
    private const string Admin = nameof(UserRole.Administrator);

    private readonly IProductService _products;

    public ProductsController(IProductService products)
    {
        _products = products;
    }

    /// <summary>Products ordered by name, each with the rooms that hold it now.</summary>
    /// <param name="includeInactive">Also list deactivated products.</param>
    /// <param name="cancellationToken">Cancelled if the client disconnects.</param>
    /// <response code="200">The products (may be empty).</response>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ProductResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProductResponse>>> GetAll([FromQuery] bool includeInactive,
        CancellationToken cancellationToken) =>
        Ok(await _products.GetAllAsync(includeInactive, cancellationToken));

    /// <summary>One product (also when deactivated).</summary>
    /// <response code="200">The product.</response>
    /// <response code="404">No product has this id.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ProductResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductResponse>> Get(int id, CancellationToken cancellationToken)
    {
        var result = await _products.GetAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>Creates a product. Administrator only.</summary>
    /// <response code="201">Created.</response>
    /// <response code="400">Validation failed.</response>
    /// <response code="409">Another product already has this name.</response>
    [HttpPost]
    [Authorize(Roles = Admin)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(ProductResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductResponse>> Create(ProductRequest request, CancellationToken cancellationToken)
    {
        var result = await _products.CreateAsync(request, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value)
            : ToProblem(result);
    }

    /// <summary>Edits a product. Send <c>isActive</c> to deactivate or reactivate it. Administrator only.</summary>
    /// <response code="200">The updated product.</response>
    /// <response code="400">Validation failed.</response>
    /// <response code="404">No product has this id.</response>
    /// <response code="409">Duplicate name, or deactivating a product that is still in stock.</response>
    [HttpPut("{id:int}")]
    [Authorize(Roles = Admin)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(ProductResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductResponse>> Update(int id, ProductRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _products.UpdateAsync(id, request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>Deactivates a product (soft delete). Refused while any room holds it. Administrator only.</summary>
    /// <response code="204">Deactivated.</response>
    /// <response code="404">No product has this id.</response>
    /// <response code="409">The product is still in stock somewhere.</response>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Deactivate(int id, CancellationToken cancellationToken)
    {
        var result = await _products.DeactivateAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : ToProblem(result);
    }
}
