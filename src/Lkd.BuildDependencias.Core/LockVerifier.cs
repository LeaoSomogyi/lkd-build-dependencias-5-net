namespace Lkd.BuildDependencias.Core;

/// <summary>Uma diferença entre o lock e o que está rodando. <c>Locked</c> nulo = o pacote nem está no lock.</summary>
public sealed record LockDrift(string Name, string? Locked, string Resolved);

/// <summary>Resultado da comparação. <c>InSync</c> = nenhuma diferença.</summary>
public sealed record LockReport(bool InSync, int Locked, int Resolved, IReadOnlyList<LockDrift> Drift);

/// <summary>
/// Compara as versões travadas com as que estão em execução. A regra é a mesma nos dois repos; o que muda é de onde vem
/// o lock: <c>packages.lock.json</c> (pronto no NuGet) aqui, <c>dependencies.lock</c> (à mão) no Maven.
/// </summary>
public static class LockVerifier
{
    /// <param name="locked">nome → versão travada.</param>
    /// <param name="resolved">O que está em execução.</param>
    /// <returns>
    /// Pacote que está no lock e NÃO está em execução não é diferença: no .NET, o lock também trava pacotes que só existem
    /// no build e que não chegam ao <c>.deps.json</c>.
    /// </returns>
    public static LockReport Verify(
        IReadOnlyDictionary<string, string> locked,
        IReadOnlyCollection<Dependency> resolved)
    {
        ArgumentNullException.ThrowIfNull(locked);
        ArgumentNullException.ThrowIfNull(resolved);

        var drift = resolved
            .Where(dependency => locked.GetValueOrDefault(dependency.Name) != dependency.Version)
            .OrderBy(dependency => dependency.Name, StringComparer.Ordinal)
            .Select(dependency => new LockDrift(
                dependency.Name,
                locked.GetValueOrDefault(dependency.Name),
                dependency.Version))
            .ToList();

        return new LockReport(drift.Count == 0, locked.Count, resolved.Count, drift);
    }
}
