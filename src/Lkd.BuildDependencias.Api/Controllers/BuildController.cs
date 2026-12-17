using System.ComponentModel;
using Lkd.BuildDependencias.Api.Dtos;
using Lkd.BuildDependencias.Api.Sbom;
using Lkd.BuildDependencias.Api.Services;
using Lkd.BuildDependencias.Api.Web;
using Lkd.BuildDependencias.Core;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.BuildDependencias.Api.Controllers;

/// <summary>
/// "De que o meu app é feito?", respondido pelo próprio artefato. Sem auth porque é um projeto de estudo: num sistema
/// real, a lista de dependências com versões ajuda um atacante e ficaria atrás de autenticação.
/// </summary>
[ApiController]
[Route("api/build")]
public sealed class BuildController(
    BuildInfoService buildInfo,
    DependencyService dependencies,
    CycloneDxDocument sbom) : ControllerBase
{
    private const string LimitDescription = "Quantidade máxima de itens (padrão 500; ajustado ao intervalo [1, 500]).";
    private const string NameDescription = "Package id exato (maiúsculas importam), ex.: MongoDB.Bson.";

    /// <summary>Peça 1: nome, versão, commit e runtime deste build.</summary>
    [HttpGet("info")]
    public ActionResult<BuildInfoResponse> GetInfo() => Ok(buildInfo.Info);

    /// <summary>Peça 2: os pacotes de terceiros em execução, diretos e transitivos.</summary>
    [HttpGet("dependencies")]
    public ActionResult<DependencyListResponse> GetDependencies(
        [FromQuery, Description(LimitDescription)] int? limit) => Ok(dependencies.List(limit));

    /// <summary>Peça 3: "por que este pacote está aqui?", o <c>dotnet nuget why</c> em runtime.</summary>
    /// <remarks>
    /// <c>string?</c> de propósito: com <c>string</c> (não anulável), o <c>[ApiController]</c> responderia o 400 de
    /// validação DELE antes de a action rodar.
    /// </remarks>
    [HttpGet("dependencies/why")]
    public ActionResult<DependencyPathResponse> GetWhy([FromQuery, Description(NameDescription)] string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Error(
                StatusCodes.Status400BadRequest,
                ProblemTypes.BadRequest,
                "Missing parameter",
                "Query parameter 'name' is required.");
        }

        if (dependencies.Why(name) is { } path)
        {
            return Ok(path);
        }

        return Error(
            StatusCodes.Status404NotFound,
            ProblemTypes.NotFound,
            "Dependency not found",
            $"Dependency '{name}' was not found.");
    }

    /// <summary>Peça 4: o SBOM CycloneDX. A rota é a mesma do endpoint <c>sbom</c> do Actuator no repo Java.</summary>
    [HttpGet("sbom/{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetSbom([Description("Só existe \"application\".")] string id) =>
        id == "application" ? File(sbom.Utf8Json, CycloneDxDocument.MediaType) : NotFound();

    /// <summary>Peça 5: o lock embutido na dll x o que está em execução.</summary>
    [HttpGet("lock")]
    public ActionResult<LockReport> GetLock() => Ok(dependencies.Lock);

    /// <summary>O <c>ProblemDetailsFactory</c> aplica o <c>CustomizeProblemDetails</c> (<c>instance</c> e <c>correlationId</c>).</summary>
    private ObjectResult Error(int status, string type, string title, string detail)
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(
            HttpContext,
            statusCode: status,
            title: title,
            type: type,
            detail: detail);

        return new ObjectResult(problem)
        {
            StatusCode = status,
            ContentTypes = { "application/problem+json" },
        };
    }
}
