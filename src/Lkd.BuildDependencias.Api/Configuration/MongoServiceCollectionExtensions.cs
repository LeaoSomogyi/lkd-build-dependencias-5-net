using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Lkd.BuildDependencias.Api.Configuration;

public static class MongoServiceCollectionExtensions
{
    /// <summary>
    /// MongoDB: <see cref="IMongoClient"/> e <see cref="IMongoDatabase"/> como <b>singleton</b>
    /// (o client mantém o pool de conexões e é thread-safe — criar um por request seria um erro clássico).
    /// </summary>
    /// <remarks>
    /// As factories são preguiçosas: o <see cref="MongoClient"/> só é criado quando alguém resolve o
    /// repository Mongo. O <c>ValidateOnBuild</c> NÃO executa factories (só confere construtores), então
    /// a aplicação sobe sem tocar no Mongo — e os testes nem registram estes dois serviços.
    /// </remarks>
    public static IServiceCollection AddMongo(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MongoOptions>(configuration.GetSection(MongoOptions.SectionName));

        services.AddSingleton<IMongoClient>(_ =>
        {
            var connectionString = configuration.GetConnectionString(MongoOptions.ConnectionStringName);
            return new MongoClient(string.IsNullOrWhiteSpace(connectionString)
                ? MongoOptions.DefaultConnectionString
                : connectionString);
        });

        services.AddSingleton<IMongoDatabase>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<MongoOptions>>().Value;
            return sp.GetRequiredService<IMongoClient>().GetDatabase(options.Database);
        });

        return services;
    }
}
