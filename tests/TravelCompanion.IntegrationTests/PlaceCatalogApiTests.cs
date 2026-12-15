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

/// <summary>Runs only when TEST_DATABASE_URL points at a disposable PostgreSQL database. Wikidata and OpenStreetMap are faked, so no request leaves the machine.</summary>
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
            services.RemoveAll<IMapDataSource>();
            services.AddSingleton<IMapDataSource>(new FakeMap());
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
            services.RemoveAll<IMapDataSource>();
            services.AddSingleton<IMapDataSource>(new FakeMap());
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

    [Fact]
    public async Task OffersOnlyPlacesFoundOnTheMapAndStoresNearbyAmenities()
    {
        if (!DatabaseConfigured) return;
        // Own ids, so places stored by the other tests (already checked) cannot leak in.
        var map = new FakeMap { TaggedIds = ["Q91001"] };
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPlaceSource>();
            services.AddSingleton<IPlaceSource>(new FakePlaceSource { IdBase = 91000 });
            services.RemoveAll<IMapDataSource>();
            services.AddSingleton<IMapDataSource>(map);
        }));
        var cityName = await SeedCityAsync(app);
        using var client = await ClientAsync(app);

        var body = await client.GetFromJsonAsync<JsonElement>($"/api/v1/places?countryCode=AM&city={Uri.EscapeDataString(cityName)}");
        Assert.Equal("openstreetmap", body.GetProperty("verification").GetString());
        var place = Assert.Single(body.GetProperty("places").EnumerateArray());
        Assert.Equal("Q91001", place.GetProperty("externalId").GetString());
        Assert.Equal("node/1", place.GetProperty("osmKey").GetString());

        await client.GetFromJsonAsync<JsonElement>($"/api/v1/places?countryCode=AM&city={Uri.EscapeDataString(cityName)}");
        Assert.Equal(1, map.TagLookups);

        var (latitude, longitude) = FakePlaceSource.Origin;
        var url = $"/api/v1/places/nearby?latitude={latitude}&longitude={longitude}&kind=food";
        var nearby = await client.GetFromJsonAsync<JsonElement>(url);
        Assert.True(nearby.GetProperty("available").GetBoolean());
        var cafe = Assert.Single(nearby.GetProperty("places").EnumerateArray());
        Assert.Equal("مقهى تجريبي", cafe.GetProperty("name").GetString());
        Assert.Equal("cafe", cafe.GetProperty("subtype").GetString());
        Assert.Equal("https://www.openstreetmap.org/node/77", cafe.GetProperty("osmUrl").GetString());
        await client.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal(1, map.AmenityLookups);

        using var badKind = await client.GetAsync($"/api/v1/places/nearby?latitude={latitude}&longitude={longitude}&kind=casino");
        Assert.Equal(HttpStatusCode.BadRequest, badKind.StatusCode);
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
        public int IdBase { get; init; } = 90000;
        public int Calls { get; private set; }
        public string Name => "test-source";

        public Task<IReadOnlyList<PlaceCandidate>> FetchAsync(decimal latitude, decimal longitude, decimal radiusKm, CancellationToken cancellationToken)
        {
            Calls++;
            if (Fail) throw new HttpRequestException("Source offline.");
            IReadOnlyList<PlaceCandidate> places =
            [
                new($"Q{IdBase + 1}", "Test museum", "متحف تجريبي", latitude + 0.01m, longitude, PlaceCategory.Museum, 40),
                new($"Q{IdBase + 2}", "Test park", null, latitude, longitude + 0.01m, PlaceCategory.Park, 5)
            ];
            return Task.FromResult(places);
        }
    }

    /// <summary>OpenStreetMap stand-in: the listed Wikidata ids are tagged on the map (all of them by default), nothing matches by name, and one cafe sits at the test origin.</summary>
    private sealed class FakeMap : IMapDataSource
    {
        private int tagLookups;
        private int amenityLookups;
        public string[]? TaggedIds { get; init; }
        public int TagLookups => tagLookups;
        public int AmenityLookups => amenityLookups;

        public Task<IReadOnlyList<MapFeature>> AmenitiesAsync(decimal south, decimal west, decimal north, decimal east, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref amenityLookups);
            var (latitude, longitude) = FakePlaceSource.Origin;
            return Task.FromResult<IReadOnlyList<MapFeature>>([new("node/77", latitude, longitude, new Dictionary<string, string> { ["amenity"] = "cafe", ["name"] = "Test cafe", ["name:ar"] = "مقهى تجريبي" })]);
        }

        public Task<IReadOnlyDictionary<string, string>> WikidataTaggedAsync(decimal south, decimal west, decimal north, decimal east, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref tagLookups);
            var ids = TaggedIds ?? ["Q90001", "Q90002"];
            return Task.FromResult<IReadOnlyDictionary<string, string>>(ids.Select((id, index) => (id, key: $"node/{index + 1}")).ToDictionary(item => item.id, item => item.key));
        }

        public Task<IReadOnlyList<MapFeature>> NamedFeaturesNearAsync(IReadOnlyList<(decimal Latitude, decimal Longitude)> points, int radiusMeters, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<MapFeature>>([]);
    }
}
