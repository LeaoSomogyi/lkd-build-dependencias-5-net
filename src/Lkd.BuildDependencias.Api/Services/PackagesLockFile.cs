using System.Text.Json;

namespace Lkd.BuildDependencias.Api.Services;

/// <summary>
/// Peça 5: o <c>packages.lock.json</c> da API, gerado pelo NuGet e EMBUTIDO na dll (<c>EmbeddedResource</c> no
/// <c>.csproj</c>). No Java, <c>META-INF/lkd/dependencies.lock</c> dentro do jar, escrito por um teste nosso.
/// </summary>
public static class PackagesLockFile
{
    public const string ResourceName = "packages.lock.json";
    private const string Framework = "net10.0";

    /// <summary>O lock embutido, ou <c>null</c> se a API foi compilada antes de existir um.</summary>
    public static Stream? OpenEmbedded() => typeof(Program).Assembly.GetManifestResourceStream(ResourceName);

    public static IReadOnlyDictionary<string, string> ReadEmbedded()
    {
        using var stream = OpenEmbedded();
        return Read(stream);
    }

    /// <summary>
    /// package id → versão resolvida. Ignora <c>"type": "Project"</c> (o Core: não tem versão nem hash no lock).
    /// Sem arquivo, o lock é vazio: tudo que roda aparece como diferença.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Read(Stream? stream)
    {
        var locked = new Dictionary<string, string>(StringComparer.Ordinal);
        if (stream is null)
        {
            return locked;
        }

        using var json = JsonDocument.Parse(stream);
        if (!json.RootElement.TryGetProperty("dependencies", out var frameworks)
            || !frameworks.TryGetProperty(Framework, out var packages))
        {
            return locked;
        }

        foreach (var package in packages.EnumerateObject())
        {
            // Direct, Transitive e CentralTransitive têm "resolved"; Project não tem.
            if (package.Value.TryGetProperty("resolved", out var resolved) && resolved.GetString() is { } version)
            {
                locked[package.Name] = version;
            }
        }

        return locked;
    }
}
