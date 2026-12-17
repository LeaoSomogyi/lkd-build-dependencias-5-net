namespace Lkd.BuildDependencias.Api.Web;

/// <summary>
/// Marcador: a action (ou o controller inteiro) exige o header <c>X-Api-Key</c>.
/// Quem valida é o <see cref="ApiKeyFilter"/>, registrado como filtro GLOBAL do MVC (igual ao post #1).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class RequireApiKeyAttribute : Attribute
{
}
