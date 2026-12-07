using CoolingSystem.Application.Dtos;
using CoolingSystem.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace CoolingSystem.Api.Controllers;

[ApiController]
[Route("api/cooling-units")]
public class CoolingUnitsController(ICoolingUnitService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CoolingUnitDto>>> GetAll(CancellationToken ct) =>
        Ok(await service.GetAllAsync(ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CoolingUnitDto>> GetById(Guid id, CancellationToken ct) =>
        await service.GetByIdAsync(id, ct) is { } unit ? Ok(unit) : NotFound();

    [HttpPost]
    public async Task<ActionResult<CoolingUnitDto>> Create(CreateCoolingUnitRequest request, CancellationToken ct)
    {
        var created = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CoolingUnitDto>> Update(Guid id, UpdateCoolingUnitRequest request, CancellationToken ct) =>
        await service.UpdateAsync(id, request, ct) is { } unit ? Ok(unit) : NotFound();

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        await service.DeleteAsync(id, ct) ? NoContent() : NotFound();
}
