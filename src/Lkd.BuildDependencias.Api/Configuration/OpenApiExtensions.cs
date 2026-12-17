using System.Net.Mime;
using System.Text.Json.Nodes;
using Lkd.BuildDependencias.Api.Dtos;
using Lkd.BuildDependencias.Api.Web;
using Microsoft.OpenApi;

namespace Lkd.BuildDependencias.Api.Configuration;

/// <summary>
/// Documento OpenAPI com o gerador NATIVO (<c>Microsoft.AspNetCore.OpenApi</c>). Tudo que no
/// springdoc se resolve com anotações (<c>@SecurityRequirement</c>, <c>@Schema(example)</c>) aqui é
/// feito com <i>transformers</i>: funções que ajustam o documento depois de gerado.
/// (Copiado do post #4, com as lições dos posts #1 a #4 já aplicadas.)
/// </summary>
public static class OpenApiExtensions
{
    private const string SchemeName = "ApiKey";

    public static IServiceCollection AddLkdOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "lkd-build-dependencias-5-net",
                    Version = "v1",
                    Description = "Post #5 da série \"ASP.NET Core vs Spring Boot\": build e dependências. Identidade do build, "
                        + "pacotes em execução, \"por que este pacote está aqui?\", SBOM CycloneDX e lock file, tudo lido do próprio "
                        + "artefato. Repo irmão (Java/Maven): https://github.com/LeaoSomogyi/lkd-build-dependencias-5-java",
                };

                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    In = ParameterLocation.Header,
                    Name = ApiKeyFilter.HeaderName,
                    Description = "Chave exigida em POST/PUT/DELETE. No Docker Compose: lkd-demo-key.",
                };

                return Task.CompletedTask;
            });

            options.AddOperationTransformer((operation, context, _) =>
            {
                // O MVC anuncia um media type por formatter (text/plain, text/json, application/*+json).
                // Limpamos só o DOCUMENTO: um [Produces("application/json")] resolveria também, mas
                // mudaria o runtime (os ProblemDetails perderiam o application/problem+json).
                KeepOnlyJson(operation.RequestBody?.Content);
                foreach (var response in operation.Responses ?? [])
                {
                    KeepOnlyJson(response.Value.Content);
                }

                if (context.Description.ActionDescriptor.EndpointMetadata.OfType<RequireApiKeyAttribute>().Any())
                {
                    operation.Security ??= [];
                    // PEGADINHA (post #1): sem passar context.Document, a referência não é resolvida e o
                    // JSON sai com "security": [{}] — sem erro nenhum, e o Authorize não envia a chave.
                    operation.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(SchemeName, context.Document)] = [],
                    });
                }

                return Task.CompletedTask;
            });

            options.AddSchemaTransformer((schema, context, _) =>
            {
                // O System.Text.Json "web" aceita número como string ("10"), e o gerador é fiel a
                // isso: type ["integer","string"] + regex. Documentamos o contrato: número.
                // (Só o DOCUMENTO muda; a desserialização continua igual.)
                if (schema.Type is { } type && (type & (JsonSchemaType.Integer | JsonSchemaType.Number)) != 0)
                {
                    schema.Type = type & ~JsonSchemaType.String;
                    schema.Pattern = null;
                }

                if (context.JsonPropertyInfo is { } property && property.DeclaringType == typeof(ProductRequest))
                {
                    // As propriedades são anuláveis no C# só para o [Required] funcionar.
                    schema.Type &= ~JsonSchemaType.Null;
                    // OpenAPI 3.1: "examples" (JSON Schema). O antigo "example" está obsoleto.
                    if (RequestExample(property.Name) is { } example)
                    {
                        schema.Examples = [example];
                    }
                }

                return Task.CompletedTask;
            });
        });

    private static void KeepOnlyJson(IDictionary<string, OpenApiMediaType>? content)
    {
        if (content is null || !content.ContainsKey(MediaTypeNames.Application.Json))
        {
            return;
        }

        foreach (var mediaType in content.Keys.Where(key => key != MediaTypeNames.Application.Json).ToList())
        {
            content.Remove(mediaType);
        }
    }

    // Mesmos valores do repo Java. O literal decimal preserva a escala: 199.90, não 199.9.
    private static JsonNode? RequestExample(string jsonName) => jsonName switch
    {
        "name" => JsonValue.Create("Teclado"),
        "sku" => JsonValue.Create("KB-001"),
        "price" => JsonValue.Create(199.90m),
        "stock" => JsonValue.Create(10),
        _ => null,
    };
}
