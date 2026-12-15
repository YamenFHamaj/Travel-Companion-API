using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TravelCompanion.Application.Identity;
using TravelCompanion.Application.Places;
using TravelCompanion.Domain.Places;
using TravelCompanion.Domain.ReferenceData;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.IntegrationTests;

/// <summary>Runs only when TEST_DATABASE_URL points at a disposable PostgreSQL database. The place source is faked, so no request reaches Wikidata.</summary>
public sealed class PlaceCatalogApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static bool DatabaseConfigured => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TEST_DATABASE_URL"));

    [Fact]
    public async Task ImportsOnceThenServesStoredPlaces()
    {
        if (!DatabaseConfigured) return;
        var source = new FakePlaceSource();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPlaceSource>();
            services.AddSingleton<IPlaceSource>(source);
        }));
        var cityName = await SeedCityAsync(app);
        using var client = await ClientAsync(app);

        var first = await client.GetFromJsonAsync<JsonElement>($"/api/v1/places?countryCode=am&city={Uri.EscapeDataString(cityName.ToUpperInvariant())}");
        var second = await client.GetFromJsonAsync<JsonElement>($"/api/v1/places?countryCode=AM&city={Uri.EscapeDataString(cityName)}");

        Assert.Equal(1, source.Calls);
        foreach (var body in new[] { first, second })
        {
            var places = body.GetProperty("places");
            Assert.Equal(["Q90001", "Q90002"], places.EnumerateArray().Select(place => place.GetProperty("externalId").GetString()));
            Assert.Equal("Museum", places[0].GetProperty("category").GetString());
            Assert.Equal("متحف تجريبي", places[0].GetProperty("arabicName").GetString());
            Assert.False(body.GetProperty("stale").GetBoolean());
        }
    }

    [Fact]
    public async Task ReportsUnknownCitiesAndUnavailableSources()
    {
        if (!DatabaseConfigured) return;
        var source = new FakePlaceSource { Fail = true };
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPlaceSource>();
            services.AddSingleton<IPlaceSource>(source);
        }));
        var cityName = await SeedCityAsync(app);
        using var client = await ClientAsync(app);

        using var unknown = await client.GetAsync("/api/v1/places?countryCode=AM&city=Nowhere-" + Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        using var invalid = await client.GetAsync("/api/v1/places?countryCode=ARM&city=Yerevan");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var unavailable = await client.GetAsync($"/api/v1/places?countryCode=AM&city={Uri.EscapeDataString(cityName)}");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
    }

    private static async Task<string> SeedCityAsync(WebApplicationFactory<Program> app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await database.Database.MigrateAsync();
        var name = "Placetown-" + Guid.NewGuid().ToString("N")[..8];
        // A point in the ocean, so the fake places never mix with other tests' places.
        var latitude = Math.Round(-30m - Random.Shared.Next(0, 9000) / 1000m, 3);
        database.Cities.Add(new City(Guid.NewGuid(), "AM", name, name, latitude, -20m));
        await database.SaveChangesAsync();
        FakePlaceSource.Origin = (latitude, -20m);
        return name;
    }

    private static async Task<HttpClient> ClientAsync(WebApplicationFactory<Program> app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var userId = Guid.NewGuid();
        var token = scope.ServiceProvider.GetRequiredService<IAccessTokenIssuer>().Issue(userId, $"{userId:N}@example.com", true, "Traveler");
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return client;
    }

    private sealed class FakePlaceSource : IPlaceSource
    {
        public static (decimal Latitude, decimal Longitude) Origin { get; set; }
        public bool Fail { get; init; }
        public int Calls { get; private set; }
        public string Name => "test-source";

        public Task<IReadOnlyList<PlaceCandidate>> FetchAsync(decimal latitude, decimal longitude, decimal radiusKm, CancellationToken cancellationToken)
        {
            Calls++;
            if (Fail) throw new HttpRequestException("Source offline.");
            IReadOnlyList<PlaceCandidate> places =
            [
                new("Q90001", "Test museum", "متحف تجريبي", latitude + 0.01m, longitude, PlaceCategory.Museum, 40),
                new("Q90002", "Test park", null, latitude, longitude + 0.01m, PlaceCategory.Park, 5)
            ];
            return Task.FromResult(places);
        }
    }
}
