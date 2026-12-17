using System.Security.Cryptography;
using System.Text;
using Lkd.BuildDependencias.Api.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Options;

namespace Lkd.BuildDependencias.Api.Web;

/// <summary>
/// API Key nas operações de escrita (copiado do post #1, sem o trace do pipeline).
/// Filtro do MVC (<see cref="IAsyncActionFilter"/>) global, que só cobra a chave onde houver
/// <see cref="RequireApiKeyAttribute"/>. Equivalente ao <c>HandlerInterceptor</c> do Spring MVC.
/// </summary>
/// <remarks>
/// Registrado como <b>scoped</b> e adicionado com <c>Filters.AddService&lt;ApiKeyFilter&gt;()</c>: o MVC pede
/// uma instância ao container a cada requisição. Diferença INTENCIONAL mantida do post #1: POST sem chave + corpo
/// inválido = 400 aqui (o <c>ModelStateInvalidFilter</c>, Order -2000, roda antes), 401 no Spring.
/// </remarks>
public sealed class ApiKeyFilter(
    IOptions<AppOptions> options,
    ProblemDetailsFactory problemDetailsFactory,
    ILogger<ApiKeyFilter> logger) : IAsyncActionFilter
{
    public const string HeaderName = "X-Api-Key";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var requiresApiKey = context.ActionDescriptor.EndpointMetadata
            .OfType<RequireApiKeyAttribute>()
            .Any();

        if (!requiresApiKey)
        {
            await next();
            return;
        }

        var httpContext = context.HttpContext;
        var provided = httpContext.Request.Headers[HeaderName].FirstOrDefault();

        if (string.IsNullOrEmpty(provided) || !IsValid(provided, options.Value.ApiKey))
        {
            logger.LogWarning(
                "API key ausente ou inválida para {Method} {Path}",
                httpContext.Request.Method,
                httpContext.Request.Path.Value);

            // O ProblemDetailsFactory aplica o CustomizeProblemDetails (correlationId, instance).
            var problem = problemDetailsFactory.CreateProblemDetails(
                httpContext,
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Unauthorized",
                type: ProblemTypes.Unauthorized,
                detail: string.IsNullOrEmpty(provided)
                    ? $"Missing {HeaderName} header."
                    : $"Invalid {HeaderName} header.");

            context.Result = new ObjectResult(problem)
            {
                StatusCode = StatusCodes.Status401Unauthorized,
                ContentTypes = { "application/problem+json" },
            };
            return;
        }

        await next();
    }

    /// <summary>Comparação em tempo constante (evita timing attack na comparação da chave).</summary>
    private static bool IsValid(string? provided, string expected)
    {
        if (string.IsNullOrEmpty(provided) || string.IsNullOrEmpty(expected))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(provided),
            Encoding.UTF8.GetBytes(expected));
    }
}
