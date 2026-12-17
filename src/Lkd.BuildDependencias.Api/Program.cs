using Lkd.BuildDependencias.Api.Configuration;
using Lkd.BuildDependencias.Api.Repositories;
using Lkd.BuildDependencias.Api.Services;
using Lkd.BuildDependencias.Api.Web;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

var builder = WebApplication.CreateBuilder(args);

// O container valida o grafo no startup em todos os ambientes (lição do post #2).
builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = true;
    options.ValidateOnBuild = true;
});

// Logging: IncludeScopes = true faz o "CorrelationId:..." aberto pelo CorrelationIdMiddleware
// (logger.BeginScope) aparecer em TODA linha de log da requisição — o equivalente do %X{...} do MDC.
builder.Logging.AddSimpleConsole(options =>
{
    options.IncludeScopes = true;
    options.SingleLine = true;
    options.UseUtcTimestamp = true;
    options.TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z' ";
});

builder.Services
    .AddControllers(options =>
    {
        // Filtro GLOBAL do MVC; só cobra a chave onde houver [RequireApiKey] (igual aos posts anteriores).
        options.Filters.AddService<ApiKeyFilter>();

        // Erros de validação com o nome JSON da propriedade ("name") e não o C# ("Name").
        options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
    })
    .AddLkdJson();
builder.Services.AddScoped<ApiKeyFilter>();

// ProblemDetails (RFC 9457) para tudo: exceções, 401, 404 e 400.
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemDetailsCustomization.Apply);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.Configure<AppOptions>(builder.Configuration.GetSection(AppOptions.SectionName));

// OpenAPI nativo (Microsoft.AspNetCore.OpenApi): título, esquema ApiKey e exemplos via transformers.
builder.Services.AddLkdOpenApi();

// Peças 1 a 5: identidade do build, pacotes em execução, SBOM e lock, lidos do próprio artefato.
builder.Services.AddBuildInventory();

builder.Services.AddMongo(builder.Configuration);                         // IMongoClient / IMongoDatabase (singleton)
builder.Services.AddScoped<IProductRepository, MongoProductRepository>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IProductService, ProductService>();

var app = builder.Build();

// Primeira linha útil de qualquer investigação: que build é este, e ele roda o que foi travado?
var build = app.Services.GetRequiredService<BuildInfoService>().Info;
var lockReport = app.Services.GetRequiredService<DependencyService>().Lock;
app.Logger.LogInformation(
    "Build: {Name} {Version} ({Commit}), {Runtime}, {Packages} pacotes NuGet em execução",
    build.Name,
    build.Version,
    build.Commit,
    build.Runtime,
    lockReport.Resolved);
if (!lockReport.InSync)
{
    app.Logger.LogWarning(
        "Lock file fora de sincronia: {Drift} pacote(s) em execução diferem do packages.lock.json embutido",
        lockReport.Drift.Count);
}

// PIPELINE: a ordem de registro é a ordem de execução (tema do post #1).
app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();

// Swagger UI em /swagger (só arquivos estáticos). Habilitado sempre: é um projeto de estudo.
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "v1");
    options.RoutePrefix = "swagger";
});

app.UseRouting();
app.MapControllers();

// Documento OpenAPI em /openapi/v1.json (endpoint de infraestrutura, não é Minimal API de negócio).
app.MapOpenApi();

app.Run();

/// <summary>
/// Expõe a classe Program (gerada pelos top-level statements) para o
/// <c>WebApplicationFactory&lt;Program&gt;</c> dos testes de integração.
/// </summary>
public partial class Program
{
}
