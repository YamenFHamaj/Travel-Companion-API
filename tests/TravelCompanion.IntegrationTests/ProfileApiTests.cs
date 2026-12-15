using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TravelCompanion.Application.Identity;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.IntegrationTests;

public sealed class ProfileApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task CreatesReadsUpdatesAndDeletesAProfile()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TEST_DATABASE_URL"))) return;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await database.Database.MigrateAsync();
        }

        // A fresh account with no profile yet; profiles belong to the signed-in user.
        using var client = await ClientForAsync(Guid.NewGuid());
        var request = CreateRequest("Yamen");
        using var createResponse = await client.PostAsJsonAsync("/api/v1/profiles", request);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ProfileResponse>();
        Assert.NotNull(created);
        Assert.Equal("AE", created.CountryOfResidenceCode);
        Assert.Contains("halal", created.DietaryPreferences);

        using var readResponse = await client.GetAsync($"/api/v1/profiles/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, readResponse.StatusCode);

        using var secondProfile = await client.PostAsJsonAsync("/api/v1/profiles", request);
        Assert.Equal(HttpStatusCode.Conflict, secondProfile.StatusCode);
        using var stranger = await ClientForAsync(Guid.NewGuid());
        using var strangerRead = await stranger.GetAsync($"/api/v1/profiles/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, strangerRead.StatusCode);

        using var updateResponse = await client.PutAsJsonAsync($"/api/v1/profiles/{created.Id}", CreateRequest("Updated"));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<ProfileResponse>();
        Assert.NotNull(updated);
        Assert.Equal("Updated", updated.FirstName);
        Assert.Contains("nature", updated.TravelInterests);

        using var deleteResponse = await client.DeleteAsync($"/api/v1/profiles/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        using var missingResponse = await client.GetAsync($"/api/v1/profiles/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);
    }

    [Fact]
    public async Task RejectsInvalidProfileInput()
    {
        using var client = await ClientForAsync(Guid.NewGuid());
        using var response = await client.PostAsJsonAsync("/api/v1/profiles", CreateRequest("Yamen") with { PreferredCurrency = "Dollars" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task RequiresSignIn()
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/profiles", CreateRequest("Yamen"));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<HttpClient> ClientForAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var token = scope.ServiceProvider.GetRequiredService<IAccessTokenIssuer>().Issue(userId, $"{userId:N}@example.com", true, "Traveler");
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return client;
    }

    private static ProfileRequest CreateRequest(string firstName) => new(
        firstName, "Hamaj", "AE", "SY", "ar", "USD", "24", false,
        "+971500000000", "emergency@example.com", "I need help. My current location is: {{currentLocation}}.",
        ["nature", "food"], ["mild"], ["halal"], ["publicTransit"], ["family"], ["Yerevan"]);

    private sealed record ProfileRequest(
        string FirstName, string LastName, string CountryOfResidenceCode, string NationalityCode,
        string PreferredLanguage, string PreferredCurrency, string TimeFormat, bool MarketingConsent,
        string EmergencyWhatsApp, string EmergencyEmail, string EmergencyMessageTemplate,
        string[] TravelInterests, string[] WeatherPreferences, string[] DietaryPreferences,
        string[] TransportPreferences, string[] TripTypes, string[] PreferredDestinations);

    private sealed record ProfileResponse(Guid Id, string FirstName, string CountryOfResidenceCode,
        string[] TravelInterests, string[] DietaryPreferences);
}
