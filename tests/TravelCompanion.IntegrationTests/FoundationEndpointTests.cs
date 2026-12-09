using System.Net;
using System.Net.Http.Json;

namespace TravelCompanion.IntegrationTests;

public sealed class FoundationEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task LiveHealthEndpointReturnsOkAndCorrelationId()
    {
        using var response = await _client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("X-Correlation-ID"));
    }

    [Fact]
    public async Task SwaggerIsAvailableInDevelopment()
    {
        using var response = await _client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ValidationUsesProblemDetails()
    {
        using var response = await _client.PostAsJsonAsync("/api/v1/diagnostics/validation-probe", new { name = "" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task UnhandledExceptionUsesSafeProblemDetails()
    {
        using var response = await _client.GetAsync("/api/v1/diagnostics/throw");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("traceId", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Intentional development diagnostic", body, StringComparison.Ordinal);
    }
}
