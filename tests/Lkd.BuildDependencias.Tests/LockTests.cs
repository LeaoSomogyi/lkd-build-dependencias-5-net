using System.Text;
using System.Text.Json;
using Lkd.BuildDependencias.Api.Services;
using Lkd.BuildDependencias.Core;
using Lkd.BuildDependencias.Tests.Infrastructure;
using static Lkd.BuildDependencias.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.BuildDependencias.Tests;

/// <summary>Peça 5: o <c>packages.lock.json</c> que o NuGet escreveu x o que está em execução.</summary>
public sealed class LockTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string MissingLock =
        "A API foi compilada SEM src/Lkd.BuildDependencias.Api/packages.lock.json. Gere os locks com "
        + "'dotnet restore Lkd.BuildDependencias.sln --force-evaluate -p:RestoreLockedMode=false' e commite-os "
        + "(no CI, o passo 'Lock que o CI geraria' imprime os arquivos).";

    private static JsonElement ReadEmbeddedLock()
    {
        using var stream = PackagesLockFile.OpenEmbedded();
        Assert.True(stream is not null, MissingLock);
        using var json = JsonDocument.Parse(stream!);
        return json.RootElement.GetProperty("dependencies").GetProperty("net10.0").Clone();
    }

    [Fact]
    public void Every_locked_package_has_version_and_content_hash()
    {
        var packages = ReadEmbeddedLock().EnumerateObject()
            .Where(p => p.Value.GetProperty("type").GetString() != "Project")
            .ToArray();

        Assert.NotEmpty(packages);
        Assert.All(packages, package =>
        {
            Assert.False(string.IsNullOrEmpty(package.Value.GetProperty("resolved").GetString()), package.Name);
            // SHA-512 em base64 = 88 caracteres.
            Assert.Equal(88, package.Value.GetProperty("contentHash").GetString()!.Length);
        });
    }

    [Fact]
    public async Task Lock_is_in_sync_with_what_is_running()
    {
        ReadEmbeddedLock(); // sem lock, falha aqui com a instrução de como gerar

        var client = factory.CreateClient();
        var total = (await ReadJson(await client.GetAsync("/api/build/dependencies"))).GetProperty("total").GetInt32();
        var root = await ReadJson(await client.GetAsync("/api/build/lock"));

        Assert.Equal(
            new[] { "inSync", "locked", "resolved", "drift" },
            root.EnumerateObject().Select(p => p.Name));
        Assert.True(root.GetProperty("inSync").GetBoolean(), root.ToString());
        Assert.Equal(0, root.GetProperty("drift").GetArrayLength());
        Assert.Equal(total, root.GetProperty("resolved").GetInt32());
        Assert.True(root.GetProperty("locked").GetInt32() >= total, root.ToString());
    }

    [Fact]
    public async Task Content_hash_of_the_sbom_is_the_one_in_the_lock()
    {
        // O mesmo hash viaja do nuget.org ao lock, do lock ao .deps.json e do .deps.json ao SBOM.
        var locked = ReadEmbeddedLock();
        var sbom = await ReadJson(await factory.CreateClient().GetAsync("/api/build/sbom/application"));
        var driver = sbom.GetProperty("components").EnumerateArray()
            .Single(c => c.GetProperty("name").GetString() == "MongoDB.Driver");

        Assert.Equal(
            "sha512-" + locked.GetProperty("MongoDB.Driver").GetProperty("contentHash").GetString(),
            driver.GetProperty("properties")[0].GetProperty("value").GetString());
    }

    [Fact]
    public void Tampered_lock_is_reported_as_drift()
    {
        var inventory = RuntimeInventory.Load("app");
        var tampered = inventory.Packages.ToDictionary(p => p.Name, p => p.Version);
        tampered["MongoDB.Driver"] = "3.13.0";
        tampered.Remove("MongoDB.Bson");

        var report = new DependencyService(inventory, tampered).Lock;

        Assert.False(report.InSync);
        Assert.Equal(
            new[] { new LockDrift("MongoDB.Bson", null, "3.14.1"), new LockDrift("MongoDB.Driver", "3.13.0", "3.14.1") },
            report.Drift);
    }

    [Fact]
    public void Reader_ignores_projects_and_accepts_a_missing_file()
    {
        const string json = """
            {
              "version": 2,
              "dependencies": {
                "net10.0": {
                  "MongoDB.Driver": { "type": "Direct", "requested": "[3.14.1, )", "resolved": "3.14.1", "contentHash": "x" },
                  "MongoDB.Bson": { "type": "Transitive", "resolved": "3.14.1", "contentHash": "y" },
                  "lkd.builddependencias.core": { "type": "Project" }
                }
              }
            }
            """;

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var locked = PackagesLockFile.Read(stream);

        Assert.Equal(new[] { "MongoDB.Bson", "MongoDB.Driver" }, locked.Keys.Order(StringComparer.Ordinal));
        Assert.Empty(PackagesLockFile.Read(null));
    }
}
