namespace Lkd.BuildDependencias.Api.Configuration;

/// <summary>
/// Seção <c>Mongo</c> do appsettings (<c>Mongo__Database</c> via env).
/// A connection string fica em <c>ConnectionStrings:MongoDb</c> (<c>ConnectionStrings__MongoDb</c> via env).
/// </summary>
public sealed class MongoOptions
{
    public const string SectionName = "Mongo";
    public const string ConnectionStringName = "MongoDb";
    public const string DefaultConnectionString = "mongodb://localhost:27017/lkd";

    public string Database { get; set; } = "lkd";
}
