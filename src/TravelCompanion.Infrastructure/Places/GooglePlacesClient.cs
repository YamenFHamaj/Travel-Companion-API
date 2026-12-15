using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TravelCompanion.Application.Places;

namespace TravelCompanion.Infrastructure.Places;

public sealed class GooglePlacesOptions
{
    public const string SectionName = "GooglePlaces";
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>
/// Google Places API (New). Place matching asks only for <c>places.id</c>, which Google bills under the free
/// "Text Search Essentials (IDs Only)" SKU; nearby results ask for rating and opening hours and are billed per call.
/// Nothing but place IDs is ever stored, as the Google Maps Platform terms require.
/// </summary>
public sealed class GooglePlacesClient(HttpClient client, IOptions<GooglePlacesOptions> options) : IGooglePlacesClient
{
    private const string TextSearchUrl = "https://places.googleapis.com/v1/places:searchText";
    private const string NearbyFieldMask = "places.id,places.displayName,places.formattedAddress,places.location,places.rating,places.userRatingCount,places.priceLevel,places.currentOpeningHours.openNow,places.googleMapsUri";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.Value.ApiKey);

    public async Task<string?> FindPlaceIdAsync(string name, decimal latitude, decimal longitude, CancellationToken cancellationToken)
    {
        using var document = await SearchAsync(GooglePlacesRequests.FindPlace(name, latitude, longitude), "places.id", cancellationToken);
        return GooglePlacesRequests.FirstPlaceId(document.RootElement);
    }

    public async Task<IReadOnlyList<NearbyServiceModel>> SearchNearbyAsync(NearbyServiceKind kind, decimal latitude, decimal longitude, string language, CancellationToken cancellationToken)
    {
        using var document = await SearchAsync(GooglePlacesRequests.Nearby(kind, latitude, longitude, language), NearbyFieldMask, cancellationToken);
        return GooglePlacesRequests.ParseNearby(document.RootElement, latitude, longitude);
    }

    private async Task<JsonDocument> SearchAsync(object body, string fieldMask, CancellationToken cancellationToken)
    {
        if (!IsConfigured) throw new InvalidOperationException("GooglePlaces:ApiKey is not configured.");
        using var message = new HttpRequestMessage(HttpMethod.Post, TextSearchUrl) { Content = JsonContent.Create(body) };
        message.Headers.Add("X-Goog-Api-Key", options.Value.ApiKey);
        message.Headers.Add("X-Goog-FieldMask", fieldMask);
        using var response = await client.SendAsync(message, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"Google Places returned {(int)response.StatusCode}.", null, response.StatusCode);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }
}

/// <summary>Request bodies and response parsing for Google Places, kept free of I/O so they can be unit tested.</summary>
public static class GooglePlacesRequests
{
    /// <summary>About 500 m: a place further than this from its Wikidata coordinates is treated as a different place.</summary>
    private const double MatchRadiusKm = 0.5;
    private const double NearbyRadiusMeters = 1500;

    public static object FindPlace(string name, decimal latitude, decimal longitude)
    {
        var (minLatitude, maxLatitude, minLongitude, maxLongitude) = GeoDistance.BoundingBox(latitude, longitude, (decimal)MatchRadiusKm);
        return new
        {
            textQuery = name,
            pageSize = 1,
            locationRestriction = new
            {
                rectangle = new
                {
                    low = new { latitude = minLatitude, longitude = minLongitude },
                    high = new { latitude = maxLatitude, longitude = maxLongitude }
                }
            }
        };
    }

    public static string TextQuery(NearbyServiceKind kind) => kind switch
    {
        NearbyServiceKind.Food => "restaurants",
        NearbyServiceKind.Medical => "hospital or medical clinic or pharmacy",
        NearbyServiceKind.Exchange => "currency exchange",
        NearbyServiceKind.Kids => "kids playground or family entertainment center",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };

    public static object Nearby(NearbyServiceKind kind, decimal latitude, decimal longitude, string language) => new
    {
        textQuery = TextQuery(kind),
        pageSize = 8,
        languageCode = language == "en" ? "en" : "ar",
        locationBias = new { circle = new { center = new { latitude, longitude }, radius = NearbyRadiusMeters } }
    };

    public static string? FirstPlaceId(JsonElement root) =>
        Places(root).Select(place => String(place, "id")).FirstOrDefault(id => !string.IsNullOrWhiteSpace(id));

    /// <summary>Google results, nearest first, dropping any that are far from the stop despite the location bias.</summary>
    public static IReadOnlyList<NearbyServiceModel> ParseNearby(JsonElement root, decimal latitude, decimal longitude)
    {
        var results = new List<NearbyServiceModel>();
        foreach (var place in Places(root))
        {
            var name = place.TryGetProperty("displayName", out var display) ? String(display, "text") : null;
            if (string.IsNullOrWhiteSpace(name) || !place.TryGetProperty("location", out var location)) continue;
            if (!location.TryGetProperty("latitude", out var lat) || !location.TryGetProperty("longitude", out var lng) || !lat.TryGetDecimal(out var placeLatitude) || !lng.TryGetDecimal(out var placeLongitude)) continue;
            var distance = GeoDistance.Kilometers(latitude, longitude, placeLatitude, placeLongitude);
            if (distance > 5) continue;
            var id = String(place, "id");
            var mapsUrl = String(place, "googleMapsUri")
                ?? (id is null ? null : $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(name)}&query_place_id={Uri.EscapeDataString(id)}");
            if (mapsUrl is null) continue;
            double? rating = place.TryGetProperty("rating", out var ratingValue) && ratingValue.TryGetDouble(out var parsedRating) ? parsedRating : null;
            int? ratingCount = place.TryGetProperty("userRatingCount", out var countValue) && countValue.TryGetInt32(out var parsedCount) ? parsedCount : null;
            bool? openNow = place.TryGetProperty("currentOpeningHours", out var hours) && hours.TryGetProperty("openNow", out var open) && open.ValueKind is JsonValueKind.True or JsonValueKind.False ? open.GetBoolean() : null;
            results.Add(new NearbyServiceModel(name.Trim(), String(place, "formattedAddress"), rating, ratingCount, PriceLevel(String(place, "priceLevel")), openNow, placeLatitude, placeLongitude, Math.Round(distance, 2), mapsUrl));
        }
        return results.OrderBy(item => item.DistanceKm).ToList();
    }

    /// <summary>Google's PRICE_LEVEL_* names as one to four currency signs, or null when unknown.</summary>
    public static string? PriceLevel(string? value) => value switch
    {
        "PRICE_LEVEL_FREE" => "0",
        "PRICE_LEVEL_INEXPENSIVE" => "1",
        "PRICE_LEVEL_MODERATE" => "2",
        "PRICE_LEVEL_EXPENSIVE" => "3",
        "PRICE_LEVEL_VERY_EXPENSIVE" => "4",
        _ => null
    };

    private static JsonElement[] Places(JsonElement root) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty("places", out var places) && places.ValueKind == JsonValueKind.Array ? [.. places.EnumerateArray()] : [];

    private static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
