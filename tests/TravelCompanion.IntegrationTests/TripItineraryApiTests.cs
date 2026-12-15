using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TravelCompanion.Application.Identity;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.IntegrationTests;

/// <summary>Runs only when TEST_DATABASE_URL points at a disposable PostgreSQL database, like the other database-backed tests.</summary>
public sealed class TripItineraryApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static bool DatabaseConfigured => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TEST_DATABASE_URL"));

    [Fact]
    public async Task ReplacesReadsAndDetectsStaleItineraryVersions()
    {
        if (!DatabaseConfigured) return;
        await MigrateAsync();
        using var client = await ClientForAsync(Guid.NewGuid());
        var tripId = await CreateTripAsync(client);

        var empty = await client.GetFromJsonAsync<JsonElement>($"/api/v1/trips/{tripId}/itinerary");
        Assert.Equal(0, empty.GetProperty("version").GetInt32());
        Assert.Equal(0, empty.GetProperty("days").GetArrayLength());

        using var saved = await client.PutAsJsonAsync($"/api/v1/trips/{tripId}/itinerary", Itinerary(0, "Garni"));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(1, (await saved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("version").GetInt32());

        var read = await client.GetFromJsonAsync<JsonElement>($"/api/v1/trips/{tripId}/itinerary");
        var stop = read.GetProperty("days")[0].GetProperty("stops")[0];
        Assert.Equal("Garni", stop.GetProperty("name").GetString());
        Assert.True(stop.GetProperty("isLocked").GetBoolean());
        Assert.True(stop.GetProperty("isOvernight").GetBoolean());
        Assert.Equal(40.112m, stop.GetProperty("latitude").GetDecimal());
        Assert.Equal("Try lavash", stop.GetProperty("extras").GetProperty("foodGuide").GetString());

        using var stale = await client.PutAsJsonAsync($"/api/v1/trips/{tripId}/itinerary", Itinerary(0, "Sevan"));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(1, (await stale.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("currentVersion").GetInt32());

        using var outOfRange = await client.PutAsJsonAsync($"/api/v1/trips/{tripId}/itinerary", Itinerary(1, "Sevan", dayIndex: 5));
        Assert.Equal(HttpStatusCode.BadRequest, outOfRange.StatusCode);
    }

    [Fact]
    public async Task HidesOtherUsersItinerariesAndDeletesStopsWithTheTrip()
    {
        if (!DatabaseConfigured) return;
        await MigrateAsync();
        using var owner = await ClientForAsync(Guid.NewGuid());
        using var stranger = await ClientForAsync(Guid.NewGuid());
        var tripId = await CreateTripAsync(owner);
        using var saved = await owner.PutAsJsonAsync($"/api/v1/trips/{tripId}/itinerary", Itinerary(0, "Garni"));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        using var strangerRead = await stranger.GetAsync($"/api/v1/trips/{tripId}/itinerary");
        Assert.Equal(HttpStatusCode.NotFound, strangerRead.StatusCode);
        using var strangerWrite = await stranger.PutAsJsonAsync($"/api/v1/trips/{tripId}/itinerary", Itinerary(1, "Sevan"));
        Assert.Equal(HttpStatusCode.NotFound, strangerWrite.StatusCode);

        using var deleted = await owner.DeleteAsync($"/api/v1/trips/{tripId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await database.Set<TravelCompanion.Domain.Trips.TripStop>().AnyAsync(stop => stop.TripId == tripId));
    }

    [Fact]
    public async Task UpdatesTripDetails()
    {
        if (!DatabaseConfigured) return;
        await MigrateAsync();
        using var client = await ClientForAsync(Guid.NewGuid());
        var tripId = await CreateTripAsync(client);

        using var updated = await client.PutAsJsonAsync($"/api/v1/trips/{tripId}", TripRequest("Renamed", 5, ("GE", "Tbilisi")));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var body = await updated.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Renamed", body.GetProperty("name").GetString());
        Assert.Equal(5, body.GetProperty("days").GetInt32());
        Assert.Equal("Tbilisi", body.GetProperty("destinations")[0].GetProperty("cityName").GetString());
    }

    private async Task MigrateAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    private async Task<HttpClient> ClientForAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var token = scope.ServiceProvider.GetRequiredService<IAccessTokenIssuer>().Issue(userId, $"{userId:N}@example.com", true, "Traveler");
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return client;
    }

    private static async Task<Guid> CreateTripAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/trips", TripRequest("Armenia", 3, ("AM", "Yerevan")));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static object TripRequest(string name, int days, (string Country, string City) destination) => new
    {
        name, currencyCode = "USD", startDate = "2027-01-01", days, adults = 2, children = 0, infants = 0, women = 1, men = 1, budget = 1500,
        destinations = new[] { new { countryCode = destination.Country, cityName = destination.City, order = 1 } }
    };

    private static object Itinerary(int expectedVersion, string name, int dayIndex = 0) => new
    {
        expectedVersion,
        days = new[]
        {
            new
            {
                dayIndex,
                stops = new[]
                {
                    new
                    {
                        name, time = "09:30", detail = "Temple", durationText = "2 hours", icon = "🏛️", cost = 12.5m,
                        latitude = 40.112m, longitude = 44.730m, isOvernight = true, isLocked = true, extras = new { foodGuide = "Try lavash" }
                    }
                }
            }
        }
    };
}
