using Lkd.BuildDependencias.Api.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.BuildDependencias.Api.Web;

/// <summary>
/// Tratamento global de exceções → ProblemDetails (RFC 9457). Equivalente ao <c>@RestControllerAdvice</c>.
/// </summary>
/// <remarks>
/// .NET 10: quando um <c>IExceptionHandler</c> retorna <c>true</c>, o middleware não emite o log padrão
/// da exceção — por isso o log é feito aqui.
/// </remarks>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // O logging scope do CorrelationIdMiddleware já fechou quando a exceção chega aqui: reabrimos.
        using (logger.BeginScope("CorrelationId:{CorrelationId}", CorrelationIdMiddleware.Get(httpContext)))
        {
            var problem = exception switch
            {
                ProductNotFoundException notFound => new ProblemDetails
                {
                    Type = ProblemTypes.NotFound,
                    Status = StatusCodes.Status404NotFound,
                    Title = "Product not found",
                    Detail = notFound.Message,
                },
                _ => new ProblemDetails
                {
                    Type = ProblemTypes.InternalServerError,
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "Internal Server Error",
                    // Nunca vazar stack trace / mensagem interna para o cliente.
                    Detail = "An unexpected error occurred.",
                },
            };

            if (problem.Status == StatusCodes.Status500InternalServerError)
            {
                logger.LogError(exception, "Exceção não tratada em {Method} {Path}",
                    httpContext.Request.Method, httpContext.Request.Path.Value);
            }
            else
            {
                logger.LogWarning("{ExceptionType}: {Message}", exception.GetType().Name, exception.Message);
            }

            httpContext.Response.StatusCode = problem.Status!.Value;

            // O IProblemDetailsService escreve application/problem+json e aplica o
            // CustomizeProblemDetails (correlationId, instance) configurado no Program.cs.
            return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = problem,
                Exception = exception,
            });
        }
    }
}
