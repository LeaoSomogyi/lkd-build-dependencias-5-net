namespace Lkd.BuildDependencias.Api.Domain;

/// <summary>
/// Lançada quando o produto não existe (ou o id não é um ObjectId válido).
/// O <c>GlobalExceptionHandler</c> traduz para 404 + ProblemDetails.
/// A mensagem vira o <c>detail</c> do ProblemDetails (mesmo texto do repo Java).
/// </summary>
public sealed class ProductNotFoundException(string id)
    : Exception($"Product '{id}' was not found.")
{
    public string ProductId { get; } = id;
}
