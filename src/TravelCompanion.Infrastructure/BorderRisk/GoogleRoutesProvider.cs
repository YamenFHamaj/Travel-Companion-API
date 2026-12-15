using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using TravelCompanion.Application.BorderRisk;

namespace TravelCompanion.Infrastructure.BorderRisk;

public sealed class GoogleRoutesOptions
{
    public const string SectionName = "GoogleRoutes";
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>Uses Google Routes only for route geometry. It never returns border, visa, or checkpoint claims.</summary>
public sealed class GoogleRoutesProvider(HttpClient client, IOptions<GoogleRoutesOptions> options) : IRouteProvider
{
    public async Task<RouteProviderResult> GetRouteAsync(RouteRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.ApiKey)) return new(false, "Google Routes", null, "GoogleRoutes:ApiKey is not configured.");
        using var message = new HttpRequestMessage(HttpMethod.Post, "https://routes.googleapis.com/directions/v2:computeRoutes");
        message.Headers.Add("X-Goog-Api-Key", options.Value.ApiKey);
        message.Headers.Add("X-Goog-FieldMask", "routes.polyline.encodedPolyline");
        message.Content = JsonContent.Create(new
        {
            origin = new { location = new { latLng = new { latitude = request.Origin.Latitude, longitude = request.Origin.Longitude } } },
            destination = new { location = new { latLng = new { latitude = request.Destination.Latitude, longitude = request.Destination.Longitude } } },
            travelMode = request.TravelMode
        });
        using var response = await client.SendAsync(message, cancellationToken);
        if (!response.IsSuccessStatusCode) return new(false, "Google Routes", null, $"Google Routes returned {(int)response.StatusCode}.");
        using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStreamAsync(cancellationToken));
        var routes = json.RootElement.TryGetProperty("routes", out var value) ? value : default;
        var polyline = routes.ValueKind == System.Text.Json.JsonValueKind.Array && routes.GetArrayLength() > 0 && routes[0].TryGetProperty("polyline", out var line) && line.TryGetProperty("encodedPolyline", out var encoded) ? encoded.GetString() : null;
        return string.IsNullOrWhiteSpace(polyline) ? new(false, "Google Routes", null, "Google Routes returned no route geometry.") : new(true, "Google Routes", polyline, null);
    }
}

public sealed class BorderCrossingDetectionService : IBorderCrossingDetectionService
{
    // Exact crossing detection needs authoritative country-boundary and checkpoint data.
    // This service intentionally returns no confirmed crossings until such a provider is configured.
    public Task<IReadOnlyList<BorderAssessmentModel>> DetectAsync(Guid tripId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<BorderAssessmentModel>>([]);
}
