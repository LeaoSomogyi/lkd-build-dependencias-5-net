using System.Text.RegularExpressions;

namespace Lkd.BuildDependencias.Api.Web;

/// <summary>
/// Correlation id (versão simples do post #1).
/// <list type="bullet">
///   <item>Lê <c>X-Correlation-Id</c>; se ausente ou fora de <c>^[A-Za-z0-9._-]{1,64}$</c>, gera um GUID
///   (mesma regra do repo Java).</item>
///   <item>Guarda em <c>HttpContext.Items</c> (lido pelo ProblemDetails) e abre um <i>logging scope</i> —
///   o equivalente do <c>MDC</c> do SLF4J.</item>
///   <item>Devolve o header em TODA resposta via <c>Response.OnStarting</c> (inclusive 4xx/5xx).</item>
/// </list>
/// </summary>
public sealed partial class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";
    public const string ItemKey = "CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = ResolveCorrelationId(context.Request.Headers[HeaderName].FirstOrDefault());
        context.Items[ItemKey] = correlationId;

        // OnStarting (e não Response.Headers[...] direto): o ExceptionHandlerMiddleware, que está POR FORA,
        // faz Response.Clear() ao tratar uma exceção e apagaria o header. Callbacks de OnStarting sobrevivem.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (logger.BeginScope("CorrelationId:{CorrelationId}", correlationId))
        {
            await next(context);
        }
    }

    /// <summary>O correlation id da requisição corrente (vazio se o middleware não rodou).</summary>
    public static string Get(HttpContext context) =>
        context.Items.TryGetValue(ItemKey, out var value) && value is string id ? id : string.Empty;

    private static string ResolveCorrelationId(string? incoming) =>
        incoming is not null && SafeCorrelationId().IsMatch(incoming)
            ? incoming
            : Guid.NewGuid().ToString(); // formato "d" (com hífens, minúsculo), igual ao UUID.randomUUID() do Java

    // \z (e não $): $ aceitaria um "\n" no fim; \z = fim absoluto, como o matches() do Java.
    [GeneratedRegex(@"^[A-Za-z0-9._-]{1,64}\z")]
    private static partial Regex SafeCorrelationId();
}
