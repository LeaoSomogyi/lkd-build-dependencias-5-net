namespace Lkd.BuildDependencias.Api.Dtos;

/// <summary><c>{"status":"UP","stack":"aspnetcore-10"}</c> (no repo Java, <c>"spring-boot-4"</c>).</summary>
public sealed record HealthResponse(string Status, string Stack);
