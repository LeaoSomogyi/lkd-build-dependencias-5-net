using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Lkd.BuildDependencias.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Lkd.BuildDependencias.Tests;

public sealed class OpenApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/swagger/index.html")]
    [InlineData("/swagger/swagger-ui.css")]
    [InlineData("/swagger/swagger-ui-bundle.js")]
    [InlineData("/swagger/index.js")]
    public async Task Swagger_routes_respond_without_api_key(string path)
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Swagger_redirects_to_the_ui()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/swagger");

        Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.Equal("swagger/index.html", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Document_has_info_and_api_key_scheme()
    {
        using var document = await GetDocumentAsync();
        var root = document.RootElement;

        var info = root.GetProperty("info");
        Assert.Equal("lkd-build-dependencias-5-net", info.GetProperty("title").GetString());
        Assert.Equal("v1", info.GetProperty("version").GetString());
        Assert.Contains(
            "https://github.com/LeaoSomogyi/lkd-build-dependencias-5-java",
            info.GetProperty("description").GetString());

        var scheme = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("ApiKey");
        Assert.Equal("apiKey", scheme.GetProperty("type").GetString());
        Assert.Equal("header", scheme.GetProperty("in").GetString());
        Assert.Equal("X-Api-Key", scheme.GetProperty("name").GetString());

        Assert.False(root.TryGetProperty("security", out _), "Não pode haver segurança global.");
    }

    [Fact]
    public async Task Only_operations_with_RequireApiKey_have_security()
    {
        using var document = await GetDocumentAsync();

        var secured = new List<string>();
        foreach (var path in document.RootElement.GetProperty("paths").EnumerateObject())
        {
            foreach (var operation in path.Value.EnumerateObject())
            {
                if (!operation.Value.TryGetProperty("security", out var security))
                {
                    continue;
                }

                // Confere o CONTEÚDO: uma referência não resolvida vira "security": [{}].
                var requirement = Assert.Single(security.EnumerateArray());
                Assert.True(requirement.TryGetProperty("ApiKey", out _), $"security vazio em {path.Name}");
                secured.Add($"{operation.Name.ToUpperInvariant()} {path.Name}");
            }
        }

        Assert.Equal(
            new[] { "DELETE /api/products/{id}", "POST /api/products", "PUT /api/products/{id}" },
            secured.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Write_operations_document_real_status_codes_and_only_json()
    {
        using var document = await GetDocumentAsync();
        var paths = document.RootElement.GetProperty("paths");

        var post = paths.GetProperty("/api/products").GetProperty("post");
        var created = Assert.Single(post.GetProperty("responses").EnumerateObject());
        Assert.Equal("201", created.Name);
        Assert.Equal(
            "application/json",
            Assert.Single(created.Value.GetProperty("content").EnumerateObject()).Name);
        Assert.Equal(
            "application/json",
            Assert.Single(post.GetProperty("requestBody").GetProperty("content").EnumerateObject()).Name);

        var delete = paths.GetProperty("/api/products/{id}").GetProperty("delete");
        Assert.Equal("204", Assert.Single(delete.GetProperty("responses").EnumerateObject()).Name);
    }

    [Fact]
    public async Task ProductRequest_has_examples_and_plain_types()
    {
        using var document = await GetDocumentAsync();
        var properties = document.RootElement
            .GetProperty("components").GetProperty("schemas")
            .GetProperty("ProductRequest").GetProperty("properties");

        AssertProperty(properties, "name", "string", "\"Teclado\"");
        AssertProperty(properties, "sku", "string", "\"KB-001\"");
        AssertProperty(properties, "price", "number", "199.90");
        AssertProperty(properties, "stock", "integer", "10");
    }

    private static void AssertProperty(JsonElement properties, string name, string type, string rawExample)
    {
        var property = properties.GetProperty(name);
        Assert.Equal(type, property.GetProperty("type").GetString());
        Assert.Equal(rawExample, Assert.Single(property.GetProperty("examples").EnumerateArray()).GetRawText());
        Assert.False(property.TryGetProperty("pattern", out _));
    }

    [Fact]
    public async Task Document_lists_the_api_endpoints_but_not_swagger_itself()
    {
        using var document = await GetDocumentAsync();
        var paths = document.RootElement.GetProperty("paths");

        foreach (var path in new[] { "/health", "/api/products", "/api/products/{id}", "/api/build/info", "/api/build/dependencies", "/api/build/dependencies/why", "/api/build/lock" })
        {
            Assert.True(paths.TryGetProperty(path, out _), $"faltou {path}");
        }

        Assert.DoesNotContain(
            paths.EnumerateObject(),
            path => path.Name.StartsWith("/swagger") || path.Name.StartsWith("/openapi"));
    }

    [Theory]
    [InlineData("/api/build/dependencies", "limit")]
    [InlineData("/api/build/dependencies/why", "name")]
    public async Task Build_endpoints_document_their_query_parameter(string path, string parameter)
    {
        using var document = await GetDocumentAsync();
        var get = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty("get");

        var documented = Assert.Single(get.GetProperty("parameters").EnumerateArray());
        Assert.Equal(parameter, documented.GetProperty("name").GetString());
        Assert.Equal("query", documented.GetProperty("in").GetString());
        Assert.False(get.TryGetProperty("security", out _));
    }

    /// <summary>Lição do post #3: conferir o schema contra a resposta REAL.</summary>
    [Fact]
    public async Task Schemas_match_the_real_responses()
    {
        using var document = await GetDocumentAsync();
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");

        Assert.Equal(
            new[] { "buildTool", "commit", "name", "runtime", "stack", "version" },
            PropertyNames(schemas.GetProperty("BuildInfoResponse")));
        Assert.Equal(
            new[] { "direct", "items", "total" },
            PropertyNames(schemas.GetProperty("DependencyListResponse")));
        Assert.Equal(
            new[] { "name", "path", "version" },
            PropertyNames(schemas.GetProperty("DependencyPathResponse")));
        Assert.Equal(
            new[] { "drift", "inSync", "locked", "resolved" },
            PropertyNames(schemas.GetProperty("LockReport")));
    }

    private static string[] PropertyNames(JsonElement schema) =>
        schema.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();

    private async Task<JsonDocument> GetDocumentAsync()
    {
        var client = factory.CreateClient();
        return JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
    }
}
