using System.Net;
using System.Text.Json;

namespace Lkd.BuildDependencias.Tests.Infrastructure;

public static class ProblemAssertions
{
    /// <summary>
    /// Valida o "esqueleto" comum de todo ProblemDetails da API e devolve o JSON. O <c>correlationId</c>
    /// do corpo vem do <c>CorrelationIdMiddleware</c> e precisa ser igual ao header <c>X-Correlation-Id</c>.
    /// </summary>
    public static async Task<JsonElement> AssertProblem(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var correlationId = Assert.Single(response.Headers.GetValues("X-Correlation-Id"));

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement.Clone();

        Assert.Equal((int)expected, root.GetProperty("status").GetInt32());
        Assert.True(root.TryGetProperty("title", out _));
        Assert.True(root.TryGetProperty("type", out _));
        Assert.True(root.TryGetProperty("instance", out _));
        Assert.Equal(correlationId, root.GetProperty("correlationId").GetString());

        return root;
    }

    public static async Task<JsonElement> ReadJson(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }
}
