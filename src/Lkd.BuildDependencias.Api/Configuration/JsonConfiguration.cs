using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace Lkd.BuildDependencias.Api.Configuration;

/// <summary>O mínimo do System.Text.Json que este post precisa (o post #3 é inteiro sobre isso).</summary>
public static class JsonConfiguration
{
    /// <summary>Aplica <see cref="Apply"/> às opções do MVC e às opções "HTTP" (usadas pelo gerador de OpenAPI).</summary>
    public static IMvcBuilder AddLkdJson(this IMvcBuilder mvc)
    {
        mvc.AddJsonOptions(options => Apply(options.JsonSerializerOptions));
        mvc.Services.ConfigureHttpJsonOptions(options => Apply(options.SerializerOptions));
        return mvc;
    }

    public static JsonSerializerOptions Apply(JsonSerializerOptions options)
    {
        // Acentos sem escape ("mecânico"). O padrão do STJ escapa TUDO fora do ASCII.
        // Continua escapando < > & ' + (sensíveis em HTML): NÃO usamos UnsafeRelaxedJsonEscaping.
        options.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);
        return options;
    }
}
