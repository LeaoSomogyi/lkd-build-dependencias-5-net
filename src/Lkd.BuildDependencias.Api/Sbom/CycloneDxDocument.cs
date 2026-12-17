using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Lkd.BuildDependencias.Api.Dtos;
using Lkd.BuildDependencias.Api.Services;

namespace Lkd.BuildDependencias.Api.Sbom;

/// <summary>
/// Peça 4, o lado "à mão": um SBOM CycloneDX 1.6 montado a partir do mesmo grafo da peça 2. Serializado UMA vez;
/// o endpoint só devolve os bytes.
/// </summary>
/// <remarks>
/// Spring Boot: declarar o <c>cyclonedx-maven-plugin</c> e expor o endpoint <c>sbom</c> do Actuator. Zero código.
/// No .NET há ferramentas que geram o arquivo no CI (<c>dotnet-CycloneDX</c>, <c>Microsoft.Sbom.Targets</c>), mas nada no
/// framework serve o documento. O que falta aqui em relação ao do Maven: licenças (o <c>.deps.json</c> não as traz).
/// </remarks>
public sealed class CycloneDxDocument
{
    public const string MediaType = "application/vnd.cyclonedx+json";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // O hash é base64: com o encoder padrão, cada "+" viraria "\u002B". O documento nunca é embutido em HTML.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public CycloneDxDocument(BuildInfoResponse info, RuntimeInventory inventory)
    {
        // nome do nó → bom-ref (a purl identifica o componente dentro do documento).
        var refs = inventory.Nodes.ToDictionary(
            node => node.Name,
            node => Purl(node.Name, node.Version),
            StringComparer.Ordinal);
        refs[inventory.Graph.Root] = Purl(info.Name, info.Version);

        var components = inventory.Nodes
            .Select(node => new Component(
                "library",
                refs[node.Name],
                node.Name,
                node.Version,
                refs[node.Name],
                HashProperty(node.ContentHash)))
            .ToList();

        // A raiz primeiro, depois os nós na mesma ordem de components. Nó sem dependências entra com dependsOn vazio.
        var dependencies = inventory.Nodes
            .Select(node => node.Name)
            .Prepend(inventory.Graph.Root)
            .Select(name => new Relationship(
                refs[name],
                inventory.Graph.DependenciesOf(name).Select(target => refs[target]).ToList()))
            .ToList();

        var root = new Component(
            "application",
            refs[inventory.Graph.Root],
            info.Name,
            info.Version,
            refs[inventory.Graph.Root],
            null);

        Utf8Json = JsonSerializer.SerializeToUtf8Bytes(
            new Bom("CycloneDX", "1.6", 1, new Metadata(root), components, dependencies),
            Json);
    }

    /// <summary>O documento pronto, em UTF-8.</summary>
    public byte[] Utf8Json { get; }

    /// <summary>O Core (projeto) não tem hash de pacote: a chave <c>properties</c> some do JSON.</summary>
    private static Property[]? HashProperty(string? contentHash) =>
        contentHash is null ? null : new[] { new Property("nuget:contentHash", contentHash) };

    private static string Purl(string name, string version) => $"pkg:nuget/{name}@{version}";

    // O subconjunto do esquema CycloneDX que usamos: https://cyclonedx.org/docs/1.6/json/
    private sealed record Bom(
        string BomFormat,
        string SpecVersion,
        int Version,
        Metadata Metadata,
        IReadOnlyList<Component> Components,
        IReadOnlyList<Relationship> Dependencies);

    private sealed record Metadata(Component Component);

    private sealed record Component(
        string Type,
        [property: JsonPropertyName("bom-ref")] string BomRef,
        string Name,
        string Version,
        string Purl,
        IReadOnlyList<Property>? Properties);

    private sealed record Property(string Name, string Value);

    private sealed record Relationship(string Ref, IReadOnlyList<string> DependsOn);
}
