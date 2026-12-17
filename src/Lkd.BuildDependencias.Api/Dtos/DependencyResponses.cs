using Lkd.BuildDependencias.Core;

namespace Lkd.BuildDependencias.Api.Dtos;

/// <summary>Peça 2. <c>Total</c> e <c>Direct</c> contam tudo; <c>limit</c> corta só <c>Items</c>.</summary>
public sealed record DependencyListResponse(int Total, int Direct, IReadOnlyList<Dependency> Items);

/// <summary>Peça 3. <c>Path</c> vai do nome do app até o pacote (os dois incluídos).</summary>
public sealed record DependencyPathResponse(string Name, string Version, IReadOnlyList<string> Path);
