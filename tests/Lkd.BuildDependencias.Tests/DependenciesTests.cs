using System.Net;
using System.Text.Json;
using Lkd.BuildDependencias.Tests.Infrastructure;
using static Lkd.BuildDependencias.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.BuildDependencias.Tests;

/// <summary>Peças 2 e 3, com o <c>.deps.json</c> real da API.</summary>
public sealed class DependenciesTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string RootName = "lkd-build-dependencias-5-net";

    private async Task<JsonElement> GetJson(string url) => await ReadJson(await factory.CreateClient().GetAsync(url));

    private static string[] Names(JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()!).ToArray();

    [Fact]
    public async Task List_has_consistent_totals_and_ordinal_order()
    {
        var root = await GetJson("/api/build/dependencies");
        var items = root.GetProperty("items").EnumerateArray().ToArray();
        var names = Names(root);

        Assert.Equal(new[] { "total", "direct", "items" }, root.EnumerateObject().Select(p => p.Name));
        Assert.All(items, item => Assert.Equal(
            new[] { "name", "version", "direct" },
            item.EnumerateObject().Select(p => p.Name)));
        Assert.Equal(items.Length, root.GetProperty("total").GetInt32());
        Assert.Equal(items.Count(i => i.GetProperty("direct").GetBoolean()), root.GetProperty("direct").GetInt32());
        Assert.Equal(names.Order(StringComparer.Ordinal), names);
        Assert.Equal(names.Length, names.Distinct().Count());
    }

    [Fact]
    public async Task Direct_dependencies_are_the_PackageReferences_of_the_api()
    {
        var root = await GetJson("/api/build/dependencies");
        var direct = root.GetProperty("items").EnumerateArray()
            .Where(i => i.GetProperty("direct").GetBoolean())
            .Select(i => i.GetProperty("name").GetString());

        Assert.Equal(
            new[]
            {
                "Microsoft.AspNetCore.OpenApi",
                "Microsoft.Extensions.DependencyModel",
                "MongoDB.Driver",
                "Swashbuckle.AspNetCore.SwaggerUI",
            },
            direct);
        Assert.Contains("MongoDB.Bson", Names(root)); // transitiva do driver
    }

    [Fact]
    public async Task Own_modules_and_the_shared_framework_are_not_items()
    {
        var names = Names(await GetJson("/api/build/dependencies"));

        Assert.DoesNotContain(names, name => name.StartsWith("Lkd.", StringComparison.Ordinal));
        Assert.DoesNotContain(RootName, names);
        // O DependencyContext.Load mescla o .deps.json do runtime compartilhado: ele não pode vazar para a lista.
        Assert.DoesNotContain(names, name => name.StartsWith("Microsoft.NETCore.App", StringComparison.Ordinal));
        Assert.DoesNotContain(names, name => name.StartsWith("Microsoft.AspNetCore.App", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Items_are_exactly_the_packages_of_the_deps_json_file()
    {
        // O arquivo cru, sem passar pelo DependencyModel: nada a mais (framework) e nada a menos.
        var file = Path.Combine(AppContext.BaseDirectory, "Lkd.BuildDependencias.Api.deps.json");
        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(file));
        var expected = json.RootElement.GetProperty("libraries").EnumerateObject()
            .Where(library => library.Value.GetProperty("type").GetString() == "package")
            .Select(library => library.Name.Split('/')[0])
            .Order(StringComparer.Ordinal);

        Assert.Equal(expected, Names(await GetJson("/api/build/dependencies")));
    }

    [Theory]
    [InlineData("0", 1)]
    [InlineData("-5", 1)]
    [InlineData("1", 1)]
    [InlineData("3", 3)]
    public async Task Limit_cuts_only_the_items(string limit, int expected)
    {
        var all = await GetJson("/api/build/dependencies");
        var root = await GetJson($"/api/build/dependencies?limit={limit}");

        Assert.Equal(expected, root.GetProperty("items").GetArrayLength());
        Assert.Equal(all.GetProperty("total").GetInt32(), root.GetProperty("total").GetInt32());
        Assert.Equal(all.GetProperty("direct").GetInt32(), root.GetProperty("direct").GetInt32());
        Assert.Equal(Names(all).Take(expected), Names(root));
    }

    [Theory]
    [InlineData("?limit=9999")]
    [InlineData("?limit=")]
    public async Task Limit_above_the_maximum_or_empty_returns_everything(string query)
    {
        var root = await GetJson($"/api/build/dependencies{query}");

        Assert.Equal(root.GetProperty("total").GetInt32(), root.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Limit_that_is_not_a_number_returns_400()
    {
        var response = await factory.CreateClient().GetAsync("/api/build/dependencies?limit=abc");

        var root = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal("One or more validation errors occurred.", root.GetProperty("title").GetString());
        Assert.True(root.GetProperty("errors").TryGetProperty("limit", out _));
    }

    [Fact]
    public async Task Why_of_a_direct_dependency_has_two_nodes()
    {
        var root = await GetJson("/api/build/dependencies/why?name=MongoDB.Driver");

        Assert.Equal(new[] { "name", "version", "path" }, root.EnumerateObject().Select(p => p.Name));
        Assert.Equal("MongoDB.Driver", root.GetProperty("name").GetString());
        Assert.Equal("3.14.1", root.GetProperty("version").GetString());
        Assert.Equal(new[] { RootName, "MongoDB.Driver" }, PathOf(root));
    }

    [Fact]
    public async Task Why_of_a_transitive_dependency_shows_who_brought_it()
    {
        var root = await GetJson("/api/build/dependencies/why?name=MongoDB.Bson");

        Assert.Equal(new[] { RootName, "MongoDB.Driver", "MongoDB.Bson" }, PathOf(root));
    }

    [Theory]
    [InlineData("nao-existe")]
    [InlineData("mongodb.bson")]               // maiúsculas importam (o NuGet em si não liga)
    [InlineData("Lkd.BuildDependencias.Core")] // nó do grafo, mas não é pacote
    [InlineData(RootName)]
    public async Task Why_of_something_that_is_not_a_package_returns_404(string name)
    {
        var response = await factory.CreateClient().GetAsync($"/api/build/dependencies/why?name={name}");

        var root = await AssertProblem(response, HttpStatusCode.NotFound);
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.5", root.GetProperty("type").GetString());
        Assert.Equal("Dependency not found", root.GetProperty("title").GetString());
        Assert.Equal($"Dependency '{name}' was not found.", root.GetProperty("detail").GetString());
        Assert.Equal("/api/build/dependencies/why", root.GetProperty("instance").GetString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("?name=")]
    [InlineData("?name=%20%20")]
    public async Task Why_without_name_returns_400(string query)
    {
        var response = await factory.CreateClient().GetAsync($"/api/build/dependencies/why{query}");

        var root = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.1", root.GetProperty("type").GetString());
        Assert.Equal("Missing parameter", root.GetProperty("title").GetString());
        Assert.Equal("Query parameter 'name' is required.", root.GetProperty("detail").GetString());
        Assert.False(root.TryGetProperty("errors", out _));
    }

    private static string[] PathOf(JsonElement root) =>
        root.GetProperty("path").EnumerateArray().Select(node => node.GetString()!).ToArray();
}
