using Lkd.BuildDependencias.Api.Domain;
using Lkd.BuildDependencias.Api.Dtos;

namespace Lkd.BuildDependencias.Api.Services;

/// <summary>
/// Regras de negócio do catálogo. Quando o produto não existe, lança
/// <see cref="ProductNotFoundException"/> (vira 404 no <c>GlobalExceptionHandler</c>).
/// </summary>
public interface IProductService
{
    Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<ProductResponse> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    Task<ProductResponse> CreateAsync(ProductRequest request, CancellationToken cancellationToken = default);

    Task<ProductResponse> UpdateAsync(string id, ProductRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}
