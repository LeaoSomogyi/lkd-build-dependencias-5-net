using System.Reflection;
using System.Runtime.InteropServices;
using Lkd.BuildDependencias.Api.Dtos;

namespace Lkd.BuildDependencias.Api.Services;

/// <summary>
/// Peça 1: lê a identidade do build dos atributos que o SDK grava no assembly. Nada foi declarado no <c>.csproj</c>:
/// desde o .NET 8 o SDK lê o <c>.git</c> e escreve <c>AssemblyInformationalVersion</c> = <c>1.0.0+&lt;sha&gt;</c>.
/// </summary>
/// <remarks>
/// Java: goal <c>build-info</c> do <c>spring-boot-maven-plugin</c> + bean <c>BuildProperties</c>. No Docker não há
/// <c>.git</c>; o commit entra com <c>-p:SourceRevisionId=...</c> (ver Dockerfile).
/// </remarks>
public sealed class BuildInfoService
{
    public BuildInfoService(Assembly assembly)
    {
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var (version, commit) = Parse(informational);

        Info = new BuildInfoResponse(
            assembly.GetCustomAttribute<AssemblyProductAttribute>()?.Product ?? assembly.GetName().Name ?? "app",
            version,
            commit,
            BuildInfoResponse.StackName,
            BuildInfoResponse.BuildToolName,
            RuntimeInformation.FrameworkDescription);
    }

    public BuildInfoResponse Info { get; }

    /// <summary><c>"1.0.0+abc"</c> → <c>("1.0.0", "abc")</c>. Sem <c>+</c> (ou com ele no fim) → commit desconhecido.</summary>
    public static (string Version, string Commit) Parse(string? informationalVersion)
    {
        var parts = (informationalVersion ?? string.Empty).Split('+', 2);
        var commit = parts.Length == 2 && parts[1].Length > 0 ? parts[1] : BuildInfoResponse.UnknownCommit;
        return (parts[0], commit);
    }
}
