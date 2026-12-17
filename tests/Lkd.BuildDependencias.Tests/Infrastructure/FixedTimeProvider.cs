namespace Lkd.BuildDependencias.Tests.Infrastructure;

/// <summary>Relógio parado, para o <c>createdAt</c> ser previsível nos testes.</summary>
public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
