namespace Lkd.BuildDependencias.Core;

/// <summary>
/// Um pacote de terceiros em execução. <paramref name="Direct"/> = declarado pelo módulo api (aresta saindo da raiz do
/// grafo). <paramref name="Name"/> é o package id no NuGet e <c>groupId:artifactId</c> no Maven.
/// </summary>
public sealed record Dependency(string Name, string Version, bool Direct);
