using System.Collections.Concurrent;
using Lkd.BuildDependencias.Api.Domain;
using Lkd.BuildDependencias.Api.Repositories;
using MongoDB.Bson;

namespace Lkd.BuildDependencias.Tests.Infrastructure;

/// <summary>
/// Fake em memória do repository: os testes exercitam o pipeline HTTP completo
/// (middlewares, filtros, formatters, controllers, services) sem precisar de um MongoDB.
/// Imita o comportamento do repo real: id que não é ObjectId => "não encontrado".
/// </summary>
public sealed class InMemoryProductRepository : IProductRepository
{
    private readonly ConcurrentDictionary<string, Product> _store = new();

    public Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Product>>(_store.Values.Select(Clone).ToList());

    public Task<Product?> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
        Task.FromResult<Product?>(ObjectId.TryParse(id, out _) && _store.TryGetValue(id, out var product)
            ? Clone(product)
            : null);

    public Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default)
    {
        product.Id ??= ObjectId.GenerateNewId().ToString();
        _store[product.Id] = Clone(product);
        return Task.FromResult(product);
    }

    public Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken = default)
    {
        if (product.Id is null || !_store.ContainsKey(product.Id))
        {
            return Task.FromResult(false);
        }

        _store[product.Id] = Clone(product);
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_store.TryRemove(id, out _));

    private static Product Clone(Product p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        Sku = p.Sku,
        Price = p.Price,
        Stock = p.Stock,
        CreatedAt = p.CreatedAt,
    };
}
