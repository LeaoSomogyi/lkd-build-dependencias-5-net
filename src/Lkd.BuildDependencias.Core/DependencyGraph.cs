namespace Lkd.BuildDependencias.Core;

/// <summary>
/// Grafo de dependências: nós, arestas e uma raiz (o app). Responde "por que este pacote está aqui?" com o caminho mais
/// curto a partir da raiz, como o <c>dotnet nuget why</c> e o <c>mvn dependency:tree -Dincludes</c>.
/// Não conhece NuGet, Maven nem <c>.deps.json</c>: só nomes.
/// </summary>
/// <remarks>
/// O grafo é imutável, então a busca em largura (BFS) roda UMA vez, no construtor, e guarda o "pai" de cada nó.
/// Os vizinhos são visitados em ordem ordinal: com dois caminhos do mesmo tamanho, o resultado é sempre o mesmo.
/// </remarks>
public sealed class DependencyGraph
{
    private readonly Dictionary<string, string[]> _edges;

    // nó -> nó de onde a BFS chegou nele (null só na raiz). Quem não está aqui não é alcançável a partir da raiz.
    private readonly Dictionary<string, string?> _parents = new(StringComparer.Ordinal);

    /// <param name="root">Nome do nó raiz (precisa ser uma chave de <paramref name="edges"/>).</param>
    /// <param name="edges">
    /// nó → nomes de quem ele usa. Aresta para um nome que não é nó (pacote podado ou só de build) é ignorada.
    /// </param>
    public DependencyGraph(string root, IReadOnlyDictionary<string, IReadOnlyCollection<string>> edges)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(edges);

        if (!edges.ContainsKey(root))
        {
            throw new ArgumentException($"Root '{root}' is not a node of the graph.", nameof(root));
        }

        Root = root;
        _edges = edges.ToDictionary(
            node => node.Key,
            node => node.Value
                .Where(target => edges.ContainsKey(target))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToArray(),
            StringComparer.Ordinal);

        Visit();
    }

    public string Root { get; }

    /// <summary>Todos os nós, alcançáveis ou não.</summary>
    public IReadOnlyCollection<string> Nodes => _edges.Keys;

    /// <summary>De quem <paramref name="node"/> depende diretamente, em ordem ordinal (vazio se o nó não existe).</summary>
    public IReadOnlyList<string> DependenciesOf(string node) =>
        _edges.TryGetValue(node, out var targets) ? targets : [];

    public bool IsDirect(string name) => DependenciesOf(Root).Contains(name, StringComparer.Ordinal);

    public bool IsReachable(string name) => _parents.ContainsKey(name);

    /// <summary>
    /// O caminho mais curto da raiz até <paramref name="name"/>, incluindo os dois. Vazio se o nó não existe ou não é
    /// alcançável. Nome comparado exatamente (maiúsculas importam).
    /// </summary>
    public IReadOnlyList<string> ShortestPath(string name)
    {
        if (!IsReachable(name))
        {
            return [];
        }

        var path = new List<string>();
        for (string? current = name; current is not null; current = _parents[current])
        {
            path.Add(current);
        }

        path.Reverse();
        return path;
    }

    private void Visit()
    {
        var queue = new Queue<string>();
        queue.Enqueue(Root);
        _parents[Root] = null;

        while (queue.TryDequeue(out var node))
        {
            foreach (var target in _edges[node])
            {
                // TryAdd = "já visitado?": é o que faz um ciclo (A -> B -> A) terminar.
                if (_parents.TryAdd(target, node))
                {
                    queue.Enqueue(target);
                }
            }
        }
    }
}
