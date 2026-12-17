using System.Net;
using System.Text.Json;
using Lkd.BuildDependencias.Tests.Infrastructure;
using static Lkd.BuildDependencias.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.BuildDependencias.Tests;

/// <summary>Peça 4: o CycloneDX montado à mão.</summary>
public sealed class SbomTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string RootRef = "pkg:nuget/lkd-build-dependencias-5-net@1.0.0";
    private const string CoreRef = "pkg:nuget/Lkd.BuildDependencias.Core@1.0.0";

    private async Task<JsonElement> GetSbom() =>
        await ReadJson(await factory.CreateClient().GetAsync("/api/build/sbom/application"));

    [Fact]
    public async Task Sbom_is_served_with_the_cyclonedx_media_type()
    {
        var response = await factory.CreateClient().GetAsync("/api/build/sbom/application");

        Assert.Equal("application/vnd.cyclonedx+json", response.Content.Headers.ContentType?.ToString());
        var root = await ReadJson(response);
        Assert.Equal("CycloneDX", root.GetProperty("bomFormat").GetString());
        Assert.Equal("1.6", root.GetProperty("specVersion").GetString());
        Assert.Equal(1, root.GetProperty("version").GetInt32());

        var app = root.GetProperty("metadata").GetProperty("component");
        Assert.Equal("application", app.GetProperty("type").GetString());
        Assert.Equal("lkd-build-dependencias-5-net", app.GetProperty("name").GetString());
        Assert.Equal("1.0.0", app.GetProperty("version").GetString());
        Assert.Equal(RootRef, app.GetProperty("bom-ref").GetString());
    }

    [Fact]
    public async Task Every_running_dependency_is_a_component_with_purl_and_hash()
    {
        var list = await ReadJson(await factory.CreateClient().GetAsync("/api/build/dependencies"));
        var components = (await GetSbom()).GetProperty("components").EnumerateArray()
            .ToDictionary(c => c.GetProperty("name").GetString()!);

        foreach (var item in list.GetProperty("items").EnumerateArray())
        {
            var name = item.GetProperty("name").GetString()!;
            var version = item.GetProperty("version").GetString();
            var component = components[name];

            Assert.Equal("library", component.GetProperty("type").GetString());
            Assert.Equal(version, component.GetProperty("version").GetString());
            Assert.Equal($"pkg:nuget/{name}@{version}", component.GetProperty("purl").GetString());
            Assert.Equal($"pkg:nuget/{name}@{version}", component.GetProperty("bom-ref").GetString());

            var property = Assert.Single(component.GetProperty("properties").EnumerateArray());
            Assert.Equal("nuget:contentHash", property.GetProperty("name").GetString());
            Assert.StartsWith("sha512-", property.GetProperty("value").GetString());
        }

        // Os pacotes e mais o Core, que é nosso e não tem hash de pacote.
        Assert.Equal(list.GetProperty("total").GetInt32() + 1, components.Count);
        Assert.False(components["Lkd.BuildDependencias.Core"].TryGetProperty("properties", out _));
    }

    [Fact]
    public async Task Dependencies_section_is_a_closed_graph_starting_at_the_app()
    {
        var dependencies = (await GetSbom()).GetProperty("dependencies").EnumerateArray()
            .ToDictionary(
                d => d.GetProperty("ref").GetString()!,
                d => d.GetProperty("dependsOn").EnumerateArray().Select(t => t.GetString()!).ToArray());

        Assert.Contains(CoreRef, dependencies[RootRef]);
        Assert.Contains("pkg:nuget/MongoDB.Driver@3.14.1", dependencies[RootRef]);
        Assert.Empty(dependencies[CoreRef]); // zero dependências, de propósito
        Assert.All(dependencies.Values.SelectMany(targets => targets), target => Assert.True(
            dependencies.ContainsKey(target),
            $"{target} não tem entrada em dependencies"));
    }

    [Fact]
    public async Task Unknown_sbom_id_returns_404()
    {
        await AssertProblem(await factory.CreateClient().GetAsync("/api/build/sbom/outro"), HttpStatusCode.NotFound);
    }
}
