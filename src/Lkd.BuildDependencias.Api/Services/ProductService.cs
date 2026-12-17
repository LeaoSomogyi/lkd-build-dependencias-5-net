using Lkd.BuildDependencias.Api.Domain;
using Lkd.BuildDependencias.Api.Dtos;
using Lkd.BuildDependencias.Api.Repositories;

namespace Lkd.BuildDependencias.Api.Services;

/// <summary>Regras do catálogo. <b>Scoped</b> (convenção da série para services no .NET).</summary>
public sealed class ProductService(IProductRepository repository, TimeProvider timeProvider) : IProductService
{
    public async Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var products = await repository.GetAllAsync(cancellationToken);
        return products.Select(ProductResponse.From).ToList();
    }

    public async Task<ProductResponse> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
        ProductResponse.From(await FindAsync(id, cancellationToken));

    public async Task<ProductResponse> CreateAsync(ProductRequest request, CancellationToken cancellationToken = default)
    {
        var product = ToEntity(request);
        product.CreatedAt = UtcNowMillis();

        var created = await repository.AddAsync(product, cancellationToken);
        return ProductResponse.From(created);
    }

    public async Task<ProductResponse> UpdateAsync(string id, ProductRequest request, CancellationToken cancellationToken = default)
    {
        var existing = await FindAsync(id, cancellationToken);

        // PUT = substituição dos campos editáveis; id e createdAt vêm do documento atual.
        var product = ToEntity(request);
        product.Id = existing.Id;
        product.CreatedAt = existing.CreatedAt;

        if (!await repository.UpdateAsync(product, cancellationToken))
        {
            throw new ProductNotFoundException(id);
        }

        return ProductResponse.From(product);
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!await repository.DeleteAsync(id, cancellationToken))
        {
            throw new ProductNotFoundException(id);
        }
    }

    private async Task<Product> FindAsync(string id, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(id, cancellationToken)
            ?? throw new ProductNotFoundException(id);

    /// <summary>Os campos são anuláveis só para o <c>[Required]</c> funcionar: aqui a validação já passou.</summary>
    private static Product ToEntity(ProductRequest request) => new()
    {
        Name = request.Name!,
        Sku = request.Sku!,
        Price = request.Price!.Value,
        Stock = request.Stock!.Value,
    };

    /// <summary>
    /// O BSON date do Mongo guarda MILISSEGUNDOS. Truncamos aqui para que a resposta do POST
    /// seja idêntica à de um GET posterior (sem os 7 dígitos de ticks do .NET).
    /// </summary>
    private DateTime UtcNowMillis()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMillisecond));
    }
}
