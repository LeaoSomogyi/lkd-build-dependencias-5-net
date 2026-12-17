using Lkd.BuildDependencias.Api.Domain;

namespace Lkd.BuildDependencias.Api.Repositories;

/// <summary>
/// Abstração de persistência: as mesmas operações do <c>ProductRepository</c> do repo Java.
/// Implementada pelo <see cref="MongoProductRepository"/> (nos testes, por um fake em memória).
/// </summary>
public interface IProductRepository
{
    Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Retorna <c>null</c> se não existir OU se o id não for um ObjectId válido.</summary>
    Task<Product?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default);

    /// <summary>Substitui o documento inteiro. <c>false</c> se não encontrou.</summary>
    Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken = default);

    /// <summary><c>false</c> se não encontrou.</summary>
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);
}
