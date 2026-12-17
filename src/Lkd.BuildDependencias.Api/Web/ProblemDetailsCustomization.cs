namespace Lkd.BuildDependencias.Api.Web;

/// <summary>
/// Ponto ÚNICO que enriquece todo ProblemDetails da aplicação — o 404/400/500 do
/// <see cref="GlobalExceptionHandler"/>, o 401 do <see cref="ApiKeyFilter"/>, o 400 de validação e o
/// 400/404 do <c>BuildController</c> (o <c>ProblemDetailsFactory</c> padrão também chama este callback).
/// </summary>
public static class ProblemDetailsCustomization
{
    public static void Apply(ProblemDetailsContext context)
    {
        var httpContext = context.HttpContext;
        var problem = context.ProblemDetails;

        // Sempre o path da requisição (mesmo critério do ProblemDetail do Spring).
        problem.Instance = httpContext.Request.Path.Value;

        // 400 do [ApiController]: o framework já preenche type/title/errors; só falta o detail.
        if (problem is HttpValidationProblemDetails && problem.Detail is null)
        {
            problem.Detail = ProblemTypes.ValidationDetail;
        }

        var correlationId = CorrelationIdMiddleware.Get(httpContext);
        if (correlationId.Length > 0)
        {
            problem.Extensions["correlationId"] = correlationId;
        }
    }
}
