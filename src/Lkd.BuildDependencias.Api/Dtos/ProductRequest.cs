using System.ComponentModel.DataAnnotations;

namespace Lkd.BuildDependencias.Api.Dtos;

/// <summary>
/// Corpo de POST/PUT em <c>/api/products</c>.
/// Com <c>[ApiController]</c>, se alguma regra falhar o MVC devolve 400 (ValidationProblemDetails)
/// ANTES de chegar na action — via <c>ModelStateInvalidFilter</c> (um action filter com Order -2000).
/// </summary>
/// <remarks>
/// As mensagens são IDÊNTICAS às do <c>ProductRequest.java</c> (Bean Validation) do repo irmão.
/// Price/Stock são anuláveis de propósito: assim "campo ausente" vira erro de validação
/// em vez de cair silenciosamente no default (0) — mesmo motivo do <c>BigDecimal</c>/<c>Integer</c> no Java.
/// </remarks>
public sealed class ProductRequest
{
    [Required(ErrorMessage = "name is required")]
    public string? Name { get; init; }

    [Required(ErrorMessage = "sku is required")]
    public string? Sku { get; init; }

    [Required(ErrorMessage = "price is required")]
    [Range(0d, double.MaxValue, MinimumIsExclusive = true, ErrorMessage = "price must be greater than 0")]
    public decimal? Price { get; init; }

    [Required(ErrorMessage = "stock is required")]
    [Range(0, int.MaxValue, ErrorMessage = "stock must be greater than or equal to 0")]
    public int? Stock { get; init; }
}
