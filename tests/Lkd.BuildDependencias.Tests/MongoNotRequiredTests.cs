using System.Net;
using System.Net.Http.Json;
using Lkd.BuildDependencias.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace Lkd.BuildDependencias.Tests;

/// <summary>
/// A factory sobe SEM <see cref="IMongoClient"/> no container — e com <c>ValidateOnBuild</c> ligado.
/// </summary>
public sealed class MongoNotRequiredTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public void Container_has_no_mongo_client()
    {
        Assert.Null(factory.Services.GetService<IMongoClient>());
        Assert.Null(factory.Services.GetService<IMongoDatabase>());
    }

    [Fact]
    public async Task Api_works_end_to_end_without_mongo()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ApiFactory.ApiKey);

        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        var created = await client.PostAsJsonAsync("/api/products", new { name = "Teclado", sku = "KB-001", price = 199.90m, stock = 10 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
    }
}
