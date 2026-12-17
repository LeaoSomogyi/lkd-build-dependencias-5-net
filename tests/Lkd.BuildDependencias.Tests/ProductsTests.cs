using System.Net;
using System.Net.Http.Json;
using Lkd.BuildDependencias.Tests.Infrastructure;
using static Lkd.BuildDependencias.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.BuildDependencias.Tests;

/// <summary>CRUD, validação, API key e ProblemDetails (versão enxuta dos posts #1 e #2).</summary>
public sealed class ProductsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string ApiKeyHeader = "X-Api-Key";

    private static readonly object ValidProduct = new { name = "Teclado", sku = "KB-001", price = 199.90m, stock = 10 };

    private HttpClient CreateClient(bool withApiKey)
    {
        var client = factory.CreateClient();
        if (withApiKey)
        {
            client.DefaultRequestHeaders.Add(ApiKeyHeader, ApiFactory.ApiKey);
        }

        return client;
    }

    [Fact]
    public async Task Health_returns_UP()
    {
        var health = await factory.CreateClient().GetFromJsonAsync<HealthDto>("/health");

        Assert.Equal("UP", health?.Status);
        Assert.Equal("aspnetcore-10", health?.Stack);
    }

    [Fact]
    public async Task Post_without_api_key_returns_401_ProblemDetails()
    {
        var response = await CreateClient(withApiKey: false).PostAsJsonAsync("/api/products", ValidProduct);

        var root = await AssertProblem(response, HttpStatusCode.Unauthorized);
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.2", root.GetProperty("type").GetString());
        Assert.Equal("Unauthorized", root.GetProperty("title").GetString());
        Assert.Equal("Missing X-Api-Key header.", root.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Post_with_wrong_api_key_returns_401()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyHeader, "chave-errada");

        var response = await client.PostAsJsonAsync("/api/products", ValidProduct);

        var root = await AssertProblem(response, HttpStatusCode.Unauthorized);
        Assert.Equal("Invalid X-Api-Key header.", root.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Post_without_api_key_and_invalid_body_returns_400_not_401()
    {
        // DIFERENÇA INTENCIONAL mantida do post #1 (no Spring: 401). Não é o foco deste post.
        var response = await CreateClient(withApiKey: false).PostAsJsonAsync("/api/products", new { name = "", price = -1 });

        await AssertProblem(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Post_with_invalid_body_returns_400_with_camelCase_errors()
    {
        var response = await CreateClient(withApiKey: true)
            .PostAsJsonAsync("/api/products", new { name = "", sku = "X", price = 0, stock = -1 });

        var root = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.1", root.GetProperty("type").GetString());
        Assert.Equal("One or more validation errors occurred.", root.GetProperty("title").GetString());
        Assert.Equal("See the 'errors' field for details.", root.GetProperty("detail").GetString());

        var errors = root.GetProperty("errors");
        Assert.Equal("name is required", errors.GetProperty("name")[0].GetString());
        Assert.Equal("price must be greater than 0", errors.GetProperty("price")[0].GetString());
        Assert.Equal("stock must be greater than or equal to 0", errors.GetProperty("stock")[0].GetString());
        Assert.False(errors.TryGetProperty("sku", out _), errors.ToString());
    }

    [Fact]
    public async Task Post_with_missing_fields_returns_required_messages()
    {
        var response = await CreateClient(withApiKey: true).PostAsJsonAsync("/api/products", new { });

        var root = await AssertProblem(response, HttpStatusCode.BadRequest);
        var errors = root.GetProperty("errors");
        Assert.Equal("name is required", errors.GetProperty("name")[0].GetString());
        Assert.Equal("sku is required", errors.GetProperty("sku")[0].GetString());
        Assert.Equal("price is required", errors.GetProperty("price")[0].GetString());
        Assert.Equal("stock is required", errors.GetProperty("stock")[0].GetString());
    }

    [Fact]
    public async Task Crud_happy_path_preserves_decimal_scale_and_millis()
    {
        var client = CreateClient(withApiKey: true);

        // CREATE
        var createResponse = await client.PostAsJsonAsync("/api/products", ValidProduct);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ProductDto>();
        Assert.NotNull(created);
        Assert.Equal(24, created.Id.Length); // ObjectId hex
        Assert.Equal(199.90m, created.Price);
        Assert.Equal(DateTimeKind.Utc, created.CreatedAt.Kind);
        Assert.Equal(ApiFactory.FixedNow.UtcDateTime, created.CreatedAt);
        Assert.EndsWith($"/api/products/{created.Id}", createResponse.Headers.Location?.ToString());

        // READ
        var fetched = await client.GetFromJsonAsync<ProductDto>($"/api/products/{created.Id}");
        Assert.Equal(created, fetched);

        // JSON cru: createdAt em ms, terminando em Z, e a ESCALA do decimal preservada (199.90, não 199.9).
        var raw = await client.GetStringAsync($"/api/products/{created.Id}");
        Assert.Contains("\"createdAt\":\"2026-12-18T12:00:00.123Z\"", raw);
        Assert.Contains("\"price\":199.90", raw);

        // LIST
        var all = await client.GetFromJsonAsync<ProductDto[]>("/api/products");
        Assert.Contains(all!, p => p.Id == created.Id);

        // UPDATE
        var updateResponse = await client.PutAsJsonAsync(
            $"/api/products/{created.Id}",
            new { name = "Teclado Mecânico", sku = "KB-001", price = 349.90m, stock = 5 });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<ProductDto>();
        Assert.Equal("Teclado Mecânico", updated?.Name);
        Assert.Equal(created.CreatedAt, updated?.CreatedAt);

        // DELETE
        var deleteResponse = await client.DeleteAsync($"/api/products/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var afterDelete = await client.GetAsync($"/api/products/{created.Id}");
        await AssertProblem(afterDelete, HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("665f1f77bcf86cd799439011")] // ObjectId válido, inexistente
    [InlineData("nao-e-um-object-id")]       // id inválido => 404 também
    public async Task Get_unknown_product_returns_404_ProblemDetails(string id)
    {
        var response = await CreateClient(withApiKey: false).GetAsync($"/api/products/{id}");

        var root = await AssertProblem(response, HttpStatusCode.NotFound);
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.5", root.GetProperty("type").GetString());
        Assert.Equal("Product not found", root.GetProperty("title").GetString());
        Assert.Equal($"Product '{id}' was not found.", root.GetProperty("detail").GetString());
        Assert.Equal($"/api/products/{id}", root.GetProperty("instance").GetString());
    }

    [Fact]
    public async Task Put_and_delete_unknown_product_return_404()
    {
        var client = CreateClient(withApiKey: true);

        var put = await client.PutAsJsonAsync("/api/products/665f1f77bcf86cd799439011", ValidProduct);
        await AssertProblem(put, HttpStatusCode.NotFound);

        var delete = await client.DeleteAsync("/api/products/665f1f77bcf86cd799439011");
        await AssertProblem(delete, HttpStatusCode.NotFound);
    }
}
