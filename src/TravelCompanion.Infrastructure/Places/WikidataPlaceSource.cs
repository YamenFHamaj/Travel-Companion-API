using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text.Json;
using TravelCompanion.Application.Places;

namespace TravelCompanion.Infrastructure.Places;

/// <summary>
/// Reads notable places from the Wikidata Query Service (data is CC0). Two small queries are cheaper for
/// the service than one query that walks the class hierarchy, which times out in dense cities.
/// </summary>
public sealed class WikidataPlaceSource(HttpClient httpClient) : IPlaceSource
{
    public const string SourceName = "wikidata";
    private const string Endpoint = "https://query.wikidata.org/sparql";
    private const int CandidateLimit = 600;

    /// <summary>Type to class mappings rarely change, so they are shared across requests to keep later imports to one query.</summary>
    private static readonly ConcurrentDictionary<string, string[]> TypeClasses = new(StringComparer.Ordinal);

    public string Name => SourceName;

    public async Task<IReadOnlyList<PlaceCandidate>> FetchAsync(decimal latitude, decimal longitude, decimal radiusKm, CancellationToken cancellationToken)
    {
        using var items = await QueryAsync(WikidataPlaceParser.NearbyItemsQuery(latitude, longitude, radiusKm, CandidateLimit), cancellationToken);
        var parsed = WikidataPlaceParser.ParseItems(items.RootElement);

        var unknownTypes = parsed.SelectMany(item => item.TypeIds).Distinct(StringComparer.Ordinal).Where(type => !TypeClasses.ContainsKey(type)).ToArray();
        if (unknownTypes.Length > 0)
        {
            using var classes = await QueryAsync(WikidataPlaceParser.TypeClassesQuery(unknownTypes), cancellationToken);
            var resolved = WikidataPlaceParser.ParseTypeClasses(classes.RootElement);
            foreach (var type in unknownTypes) TypeClasses[type] = resolved.TryGetValue(type, out var found) ? found : [];
        }

        var candidates = new List<PlaceCandidate>();
        foreach (var item in parsed)
        {
            var category = WikidataPlaceParser.Classify(item.TypeIds.SelectMany(type => TypeClasses.TryGetValue(type, out var found) ? found : []));
            if (category is null) continue;
            candidates.Add(new PlaceCandidate(item.Id, item.EnglishName ?? item.ArabicName!, item.ArabicName, item.Latitude, item.Longitude, category.Value, item.Sitelinks));
        }
        return candidates;
    }

    private async Task<JsonDocument> QueryAsync(string query, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint) { Content = new FormUrlEncodedContent([new("query", query)]) };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/sparql-results+json"));
        using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"Wikidata Query Service returned {(int)response.StatusCode}.", null, response.StatusCode);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }
}
