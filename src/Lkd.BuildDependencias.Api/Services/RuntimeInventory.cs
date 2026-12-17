using Lkd.BuildDependencias.Core;
// Aliases em vez de "using Microsoft.Extensions.DependencyModel": aquele namespace também tem um tipo "Dependency".
using DependencyContext = Microsoft.Extensions.DependencyModel.DependencyContext;
using RuntimeLibrary = Microsoft.Extensions.DependencyModel.RuntimeLibrary;

namespace Lkd.BuildDependencias.Api.Services;

/// <summary>
/// Um nó do grafo, fora a raiz. <c>IsPackage</c> = veio do NuGet (o <c>Core</c> é projeto nosso).
/// <c>ContentHash</c> no formato do <c>.deps.json</c>: <c>sha512-&lt;base64&gt;</c>.
/// </summary>
public sealed record RuntimeNode(string Name, string Version, string? ContentHash, bool IsPackage);

/// <summary>
/// "O que está realmente rodando": o <c>.deps.json</c> que o SDK grava ao lado da dll, lido com
/// <c>Microsoft.Extensions.DependencyModel</c> e transformado no grafo do Core. Imutável; montado uma vez (singleton).
/// </summary>
/// <remarks>
/// Java: o mesmo papel é do SBOM no classpath (<c>META-INF/sbom/application.cdx.json</c>). Aqui o inventário já nasce com
/// o build; o SBOM é que a gente monta a partir dele (<c>Sbom/CycloneDxDocument.cs</c>).
/// </remarks>
public sealed class RuntimeInventory
{
    private RuntimeInventory(DependencyGraph graph, IReadOnlyList<RuntimeNode> nodes)
    {
        Graph = graph;
        Nodes = nodes;
        Packages = nodes
            .Where(node => node.IsPackage)
            .Select(node => new Dependency(node.Name, node.Version, graph.IsDirect(node.Name)))
            .ToList();
    }

    public DependencyGraph Graph { get; }

    /// <summary>Todos os nós menos a raiz (inclui o Core), em ordem ordinal.</summary>
    public IReadOnlyList<RuntimeNode> Nodes { get; }

    /// <summary>Só os pacotes de terceiros, em ordem ordinal.</summary>
    public IReadOnlyList<Dependency> Packages { get; }

    /// <param name="rootName">
    /// Como a raiz aparece nas respostas. No <c>.deps.json</c> ela tem o nome do ASSEMBLY (<c>Lkd.BuildDependencias.Api</c>);
    /// no contrato é o <c>name</c> do <c>/api/build/info</c>.
    /// </param>
    /// <remarks>
    /// PEGADINHA 1: <c>Load(typeof(Program).Assembly)</c>, não <c>DependencyContext.Default</c>. O <c>Default</c> usa o
    /// assembly de ENTRADA, que nos testes é o <c>testhost</c>.
    /// </remarks>
    public static RuntimeInventory Load(string rootName)
    {
        var assembly = typeof(Program).Assembly;
        var context = DependencyContext.Load(assembly)
            ?? throw new InvalidOperationException($"{assembly.GetName().Name}.deps.json não encontrado ao lado da dll.");

        return Create(context, assembly.GetName().Name!, rootName);
    }

    public static RuntimeInventory Create(DependencyContext context, string rootLibrary, string rootName)
    {
        // Package id não diferencia maiúsculas; o nome que vale é o da library.
        var libraries = new Dictionary<string, RuntimeLibrary>(StringComparer.OrdinalIgnoreCase);
        foreach (var library in context.RuntimeLibraries)
        {
            libraries.TryAdd(library.Name, library);
        }

        if (!libraries.TryGetValue(rootLibrary, out var root))
        {
            throw new InvalidOperationException($"'{rootLibrary}' não está no .deps.json.");
        }

        string NodeName(RuntimeLibrary library) => ReferenceEquals(library, root) ? rootName : library.Name;

        var edges = new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal);
        foreach (var library in libraries.Values)
        {
            var targets = new List<string>();
            foreach (var dependency in library.Dependencies)
            {
                // Aresta sem library: pacote podado pelo SDK (o framework já traz) ou só de build.
                if (libraries.TryGetValue(dependency.Name, out var target))
                {
                    targets.Add(NodeName(target));
                }
            }

            edges[NodeName(library)] = targets;
        }

        var graph = new DependencyGraph(rootName, edges);

        // PEGADINHA 2: o Load MESCLA o .deps.json do app com os do framework compartilhado. O Microsoft.NETCore.App
        // aparece como library de Type "package" (Microsoft.NETCore.App.Runtime.<rid>), sem hash e sem NENHUMA aresta
        // chegando nele. Filtrar só por Type == "package" contaria o framework como dependência do app e acusaria drift
        // no lock. "Alcançável a partir da raiz" é a regra que separa o que o app pediu do que o runtime traz.
        var nodes = libraries.Values
            .Where(library => !ReferenceEquals(library, root) && graph.IsReachable(library.Name))
            .OrderBy(library => library.Name, StringComparer.Ordinal)
            .Select(library => new RuntimeNode(
                library.Name,
                library.Version,
                string.IsNullOrEmpty(library.Hash) ? null : library.Hash,
                library.Type == "package"))
            .ToList();

        return new RuntimeInventory(graph, nodes);
    }
}
