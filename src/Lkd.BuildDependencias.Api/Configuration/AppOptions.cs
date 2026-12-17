namespace Lkd.BuildDependencias.Api.Configuration;

/// <summary>Seção <c>App</c> do appsettings. Sobrescrevível por variável de ambiente: <c>App__ApiKey</c>.</summary>
public sealed class AppOptions
{
    public const string SectionName = "App";

    public string ApiKey { get; set; } = "lkd-demo-key";
}
