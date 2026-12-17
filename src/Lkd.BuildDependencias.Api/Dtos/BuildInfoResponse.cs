namespace Lkd.BuildDependencias.Api.Dtos;

/// <summary>Peça 1: identidade do build. <c>Commit</c> é <c>"unknown"</c> quando o build não soube o commit.</summary>
public sealed record BuildInfoResponse(
    string Name,
    string Version,
    string Commit,
    string Stack,
    string BuildTool,
    string Runtime)
{
    public const string StackName = "aspnetcore-10";
    public const string BuildToolName = "msbuild + nuget";
    public const string UnknownCommit = "unknown";
}
