using Lkd.BuildDependencias.Api.Dtos;
using Lkd.BuildDependencias.Api.Services;
using Lkd.BuildDependencias.Api.Web;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.BuildDependencias.Api.Controllers;

/// <summary>CRUD do catálogo. Leitura é pública; escrita exige <c>X-Api-Key</c> (<see cref="RequireApiKeyAttribute"/>).</summary>
[ApiController]
[Route("api/products")]
public sealed class ProductsController(IProductService productService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProductResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var products = await productService.GetAllAsync(cancellationToken);
        return Ok(products);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ProductResponse>> GetById(string id, CancellationToken cancellationToken)
    {
        var product = await productService.GetByIdAsync(id, cancellationToken);
        return Ok(product);
    }

    [HttpPost]
    [RequireApiKey]
    // Só documentação: sem isto o OpenAPI anuncia "200" (ele lê a assinatura, não o corpo do método).
    [ProducesResponseType<ProductResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ProductResponse>> Create(
        [FromBody] ProductRequest request,
        CancellationToken cancellationToken)
    {
        var created = await productService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    [RequireApiKey]
    public async Task<ActionResult<ProductResponse>> Update(
        string id,
        [FromBody] ProductRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await productService.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id}")]
    [RequireApiKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        await productService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
