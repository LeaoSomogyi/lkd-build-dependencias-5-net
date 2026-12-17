using Lkd.BuildDependencias.Api.Domain;

namespace Lkd.BuildDependencias.Api.Dtos;

/// <summary>
/// Representação pública do produto, em camelCase: <c>{ "id", "name", "sku", "price", "stock", "createdAt" }</c>.
/// Mapeada à mão: o post #4 é que trata de mappers.
/// </summary>
public sealed record ProductResponse(
    string Id,
    string Name,
    string Sku,
    decimal Price,
    int Stock,
    DateTime CreatedAt)
{
    /// <summary>O <c>Id</c> só é nulo antes do insert; depois que saiu do repository, sempre existe.</summary>
    public static ProductResponse From(Product product) =>
        new(product.Id!, product.Name, product.Sku, product.Price, product.Stock, product.CreatedAt);
}
