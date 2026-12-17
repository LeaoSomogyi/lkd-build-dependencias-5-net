using Lkd.BuildDependencias.Core;

namespace Lkd.BuildDependencias.Tests;

/// <summary>Core, sem HTTP e sem NuGet. Os mesmos casos do <c>DependencyGraphTest</c> do repo Java.</summary>
public sealed class DependencyGraphTests
{
    private static DependencyGraph Graph(params (string Node, string[] Targets)[] nodes) =>
        new(
            "app",
            nodes.ToDictionary(
                node => node.Node,
                node => (IReadOnlyCollection<string>)node.Targets,
                StringComparer.Ordinal));

    [Fact]
    public void Direct_dependency_has_a_path_of_two_nodes()
    {
        var graph = Graph(("app", ["driver"]), ("driver", []));

        Assert.Equal(new[] { "app", "driver" }, graph.ShortestPath("driver"));
        Assert.True(graph.IsDirect("driver"));
    }

    [Fact]
    public void Transitive_dependency_uses_the_shortest_path()
    {
        var graph = Graph(
            ("app", ["a", "driver"]),
            ("a", ["b"]),
            ("b", ["bson"]),
            ("driver", ["bson"]),
            ("bson", []));

        Assert.Equal(new[] { "app", "driver", "bson" }, graph.ShortestPath("bson"));
        Assert.False(graph.IsDirect("bson"));
    }

    [Fact]
    public void Ties_are_resolved_by_ordinal_order()
    {
        // Dois caminhos de 3 nós. Ordem ordinal: "Zeta" vem antes de "alfa" (maiúsculas primeiro).
        var graph = Graph(("app", ["alfa", "Zeta"]), ("alfa", ["x"]), ("Zeta", ["x"]), ("x", []));

        Assert.Equal(new[] { "app", "Zeta", "x" }, graph.ShortestPath("x"));
    }

    [Fact]
    public void Cycles_do_not_loop_forever()
    {
        var graph = Graph(("app", ["a"]), ("a", ["b"]), ("b", ["a", "app"]));

        Assert.Equal(new[] { "app", "a", "b" }, graph.ShortestPath("b"));
    }

    [Fact]
    public void Unknown_or_unreachable_names_have_no_path()
    {
        var graph = Graph(("app", ["a"]), ("a", []), ("island", ["a"]));

        Assert.Empty(graph.ShortestPath("nope"));
        Assert.Empty(graph.ShortestPath("A")); // maiúsculas importam
        Assert.Empty(graph.ShortestPath("island"));
        Assert.Contains("island", graph.Nodes);
        Assert.False(graph.IsReachable("island"));
    }

    [Fact]
    public void Edges_to_names_that_are_not_nodes_are_ignored()
    {
        var graph = Graph(("app", ["a", "pruned"]), ("a", []));

        Assert.Equal(new[] { "a" }, graph.DependenciesOf("app"));
        Assert.False(graph.IsDirect("pruned"));
        Assert.Empty(graph.ShortestPath("pruned"));
    }

    [Fact]
    public void Root_path_is_the_root_itself()
    {
        Assert.Equal(new[] { "app" }, Graph(("app", [])).ShortestPath("app"));
    }

    [Fact]
    public void Root_must_be_a_node()
    {
        Assert.Throws<ArgumentException>(() => Graph(("other", [])));
    }
}
