using Lkd.BuildDependencias.Api.Sbom;
using Lkd.BuildDependencias.Api.Services;

namespace Lkd.BuildDependencias.Api.Configuration;

public static class BuildInventoryExtensions
{
    /// <summary>
    /// Peças 1 a 5. Tudo singleton: o que o build gravou no artefato não muda em runtime, então é lido uma vez.
    /// </summary>
    public static IServiceCollection AddBuildInventory(this IServiceCollection services)
    {
        services.AddSingleton(_ => new BuildInfoService(typeof(Program).Assembly));
        services.AddSingleton(sp => RuntimeInventory.Load(sp.GetRequiredService<BuildInfoService>().Info.Name));
        services.AddSingleton(sp => new DependencyService(
            sp.GetRequiredService<RuntimeInventory>(),
            PackagesLockFile.ReadEmbedded()));
        services.AddSingleton(sp => new CycloneDxDocument(
            sp.GetRequiredService<BuildInfoService>().Info,
            sp.GetRequiredService<RuntimeInventory>()));
        return services;
    }
}
