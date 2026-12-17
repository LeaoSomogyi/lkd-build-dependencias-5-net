namespace Lkd.BuildDependencias.Api.Web;

/// <summary>
/// URIs de <c>type</c> e textos fixos dos ProblemDetails. São os MESMOS do repo Java
/// (lá configurados à mão para ficarem iguais aos defaults do ASP.NET Core).
/// </summary>
public static class ProblemTypes
{
    public const string BadRequest = "https://tools.ietf.org/html/rfc9110#section-15.5.1";
    public const string Unauthorized = "https://tools.ietf.org/html/rfc9110#section-15.5.2";
    public const string NotFound = "https://tools.ietf.org/html/rfc9110#section-15.5.5";
    public const string InternalServerError = "https://tools.ietf.org/html/rfc9110#section-15.6.1";

    public const string ValidationDetail = "See the 'errors' field for details.";
}
