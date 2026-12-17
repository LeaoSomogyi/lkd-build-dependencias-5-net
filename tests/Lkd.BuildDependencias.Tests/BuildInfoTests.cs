using Lkd.BuildDependencias.Api.Services;
using Lkd.BuildDependencias.Tests.Infrastructure;
using static Lkd.BuildDependencias.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.BuildDependencias.Tests;

/// <summary>Peça 1.</summary>
public sealed class BuildInfoTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Info_describes_this_build()
    {
        var root = await ReadJson(await factory.CreateClient().GetAsync("/api/build/info"));

        Assert.Equal(
            new[] { "name", "version", "commit", "stack", "buildTool", "runtime" },
            root.EnumerateObject().Select(p => p.Name));
        Assert.Equal("lkd-build-dependencias-5-net", root.GetProperty("name").GetString());
        Assert.Equal("1.0.0", root.GetProperty("version").GetString());
        Assert.Equal("aspnetcore-10", root.GetProperty("stack").GetString());
        Assert.Equal("msbuild + nuget", root.GetProperty("buildTool").GetString());
        Assert.StartsWith(".NET 10.", root.GetProperty("runtime").GetString());

        // Com .git: o sha de 40 caracteres que o SDK achou sozinho. Sem .git: "unknown".
        Assert.Matches("^([0-9a-f]{40}|unknown)$", root.GetProperty("commit").GetString());
    }

    [Theory]
    [InlineData("1.0.0+3c84ce4", "1.0.0", "3c84ce4")]
    [InlineData("1.0.0+unknown", "1.0.0", "unknown")] // Docker sem SOURCE_COMMIT
    [InlineData("1.0.0", "1.0.0", "unknown")]         // build sem .git
    [InlineData("1.0.0+", "1.0.0", "unknown")]
    [InlineData(null, "", "unknown")]
    public void Informational_version_is_split_at_the_plus_sign(string? informational, string version, string commit)
    {
        Assert.Equal((version, commit), BuildInfoService.Parse(informational));
    }
}
