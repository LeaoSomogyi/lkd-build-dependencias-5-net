using Lkd.BuildDependencias.Api.Configuration;
using Lkd.BuildDependencias.Api.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MongoDB.Driver;

namespace Lkd.BuildDependencias.Tests.Infrastructure;

/// <summary>
/// Sobe a API inteira em memória (TestServer) a partir do <c>Program</c> real, com <c>ValidateScopes</c> e
/// <c>ValidateOnBuild</c> ligados, trocando só o que encosta no Mongo. O inventário, o SBOM e o lock são os REAIS:
/// saem do <c>.deps.json</c> e da dll da API copiados para a pasta dos testes.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string ApiKey = "test-api-key";

    /// <summary>Hora fixa dos testes (já truncada em milissegundos).</summary>
    public static readonly DateTimeOffset FixedNow = new(2026, 12, 18, 12, 0, 0, 123, TimeSpan.Zero);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            // 1) Sem Mongo: nem o client, nem o database, nem o repository Mongo ficam no container.
            //    Se sobrasse alguém dependendo deles, o ValidateOnBuild derrubaria a factory.
            services.RemoveAll<IMongoClient>();
            services.RemoveAll<IMongoDatabase>();
            services.RemoveAll<IProductRepository>();

            // 2) O fake em memória (singleton: o "banco" vive enquanto a factory viver).
            services.AddSingleton<IProductRepository, InMemoryProductRepository>();

            // 3) Relógio fixo (último registro vence).
            services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedNow));

            // 4) Chave conhecida pelos testes (PostConfigure roda depois de toda a configuração).
            services.PostConfigure<AppOptions>(options => options.ApiKey = ApiKey);
        });
    }
}
