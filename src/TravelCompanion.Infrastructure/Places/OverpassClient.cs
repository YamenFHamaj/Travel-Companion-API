using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelCompanion.Application.Places;

namespace TravelCompanion.Infrastructure.Places;

public sealed class OverpassOptions
{
    public const string SectionName = "Overpass";

    /// <summary>Public Overpass servers, tried in order; any of them is often busy, so more than one is listed.</summary>
    public string[] Endpoints { get; set; } =
    [
        "https://overpass-api.de/api/interpreter",
        "https://maps.mail.ru/osm/tools/overpass/api/interpreter",
        "https://overpass.kumi.systems/api/interpreter"
    ];
}

#pragma warning disable CA1848 // Dedicated logging source generators are introduced with production observability.
#pragma warning disable CA1873 // Log arguments are cheap locals.

/// <summary>
/// OpenStreetMap data through the public Overpass API (ODbL). Servers that answer busy, broken or non-JSON are
/// skipped in favour of the next mirror; at most two queries run at once to respect the shared servers.
/// </summary>
public sealed class OverpassClient(HttpClient client, IOptions<OverpassOptions> options, ILogger<OverpassClient> logger) : IMapDataSource
{
    private static readonly SemaphoreSlim Gate = new(2, 2);
    private static readonly TimeSpan PerServerTimeout = TimeSpan.FromSeconds(25);

    /// <summary>The mirror that last answered; the next query starts there, so a busy main server costs one timeout, not one per query.</summary>
    private static int preferredEndpoint;

    public async Task<IReadOnlyList<MapFeature>> AmenitiesAsync(decimal south, decimal west, decimal north, decimal east, CancellationToken cancellationToken)
    {
        var body = await QueryAsync(OverpassQueries.Amenities(south, west, north, east), json: true, cancellationToken);
        using var document = JsonDocument.Parse(body);
        return OverpassQueries.ParseFeatures(document.RootElement);
    }

    public async Task<IReadOnlyDictionary<string, string>> WikidataTaggedAsync(decimal south, decimal west, decimal north, decimal east, CancellationToken cancellationToken) =>
        OverpassQueries.ParseWikidataCsv(await QueryAsync(OverpassQueries.WikidataTagged(south, west, north, east), json: false, cancellationToken));

    public async Task<IReadOnlyList<MapFeature>> NamedFeaturesNearAsync(IReadOnlyList<(decimal Latitude, decimal Longitude)> points, int radiusMeters, CancellationToken cancellationToken)
    {
        if (points.Count == 0) return [];
        var body = await QueryAsync(OverpassQueries.NamedNear(points, radiusMeters), json: true, cancellationToken);
        using var document = JsonDocument.Parse(body);
        return OverpassQueries.ParseFeatures(document.RootElement);
    }

    private async Task<string> QueryAsync(string query, bool json, CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            Exception? lastError = null;
            var endpoints = options.Value.Endpoints;
            var start = Volatile.Read(ref preferredEndpoint) % Math.Max(1, endpoints.Length);
            for (var attempt = 0; attempt < endpoints.Length; attempt++)
            {
                var index = (start + attempt) % endpoints.Length;
                var endpoint = endpoints[index];
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(PerServerTimeout);
                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new FormUrlEncodedContent([new("data", query)]) };
                    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(json ? "application/json" : "text/csv"));
                    using var response = await client.SendAsync(request, timeout.Token);
                    var body = await response.Content.ReadAsStringAsync(timeout.Token);
                    // Overpass reports overload and internal errors as HTML, sometimes with status 200.
                    if (response.IsSuccessStatusCode && OverpassQueries.LooksValid(body, json))
                    {
                        Volatile.Write(ref preferredEndpoint, index);
                        return body;
                    }
                    lastError = new HttpRequestException($"Overpass server {endpoint} returned {(int)response.StatusCode} without data.");
                }
                catch (Exception error) when (!cancellationToken.IsCancellationRequested && error is HttpRequestException or OperationCanceledException)
                {
                    lastError = error;
                }
                var failedEndpoint = endpoint;
                var reason = lastError?.Message;
                logger.LogInformation("Overpass server {Endpoint} unavailable ({Reason}); trying the next one.", failedEndpoint, reason);
            }
            throw new HttpRequestException("No Overpass server could answer.", lastError);
        }
        finally
        {
            Gate.Release();
        }
    }
}

#pragma warning restore CA1873
#pragma warning restore CA1848
