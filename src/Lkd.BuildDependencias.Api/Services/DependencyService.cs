using Lkd.BuildDependencias.Api.Dtos;
using Lkd.BuildDependencias.Core;

namespace Lkd.BuildDependencias.Api.Services;

/// <summary>Peças 2, 3 e 5. Singleton: o inventário e o lock não mudam enquanto o processo viver.</summary>
public sealed class DependencyService
{
    /// <summary>Padrão e teto do <c>?limit=</c>. Fora de [1, 500]: ajustado, sem erro.</summary>
    public const int MaxLimit = 500;

    private readonly RuntimeInventory _inventory;
    private readonly Dictionary<string, Dependency> _packagesByName;
    private readonly int _direct;

    public DependencyService(RuntimeInventory inventory, IReadOnlyDictionary<string, string> lockedVersions)
    {
        _inventory = inventory;
        _packagesByName = inventory.Packages.ToDictionary(package => package.Name, StringComparer.Ordinal);
        _direct = inventory.Packages.Count(package => package.Direct);
        Lock = LockVerifier.Verify(lockedVersions, inventory.Packages);
    }

    /// <summary>Peça 5: o lock embutido x o que está em execução.</summary>
    public LockReport Lock { get; }

    /// <summary>Peça 2: pacotes de terceiros em ordem ordinal. <paramref name="limit"/> corta só os itens.</summary>
    public DependencyListResponse List(int? limit) =>
        new(
            _inventory.Packages.Count,
            _direct,
            _inventory.Packages.Take(Math.Clamp(limit ?? MaxLimit, 1, MaxLimit)).ToList());

    /// <summary>
    /// Peça 3: caminho mais curto do app até o pacote. <c>null</c> se não for um pacote em execução (o Core e o próprio
    /// app também não são: eles são nós do grafo, não itens).
    /// </summary>
    public DependencyPathResponse? Why(string name) =>
        _packagesByName.TryGetValue(name, out var package)
            ? new DependencyPathResponse(package.Name, package.Version, _inventory.Graph.ShortestPath(package.Name))
            : null;
}
