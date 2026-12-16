using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace TravelCompanion.Infrastructure.ReferenceData;

/// <summary>Arabic Wikidata labels (CC0) for GeoNames ids, through the Wikidata Query Service.</summary>
public static class WikidataArabicLabels
{
    private const string Endpoint = "https://query.wikidata.org/sparql";

    /// <summary>Words that start the name of an area, not a town. "مدينة" is not one: مدينة عيسى and مدينة حمد are towns.</summary>
    private static readonly string[] AreaPrefixes = ["محافظة", "ولاية", "إمارة", "امارة", "مقاطعة", "قضاء", "ناحية", "بلدية", "منطقة", "استان", "إقليم", "لواء"];

    public static string Query(IEnumerable<int> geoNameIds) =>
        "SELECT ?gn ?ar WHERE { VALUES ?gn { " + string.Join(' ', geoNameIds.Select(id => $"\"{id.ToString(CultureInfo.InvariantCulture)}\"")) +
        " } ?item wdt:P1566 ?gn ; rdfs:label ?ar . FILTER(LANG(?ar) = \"ar\") }";

    public static async Task<Dictionary<int, string>> FetchAsync(HttpClient client, IEnumerable<int> geoNameIds, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint) { Content = new FormUrlEncodedContent([new("query", Query(geoNameIds))]) };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/sparql-results+json"));
        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"Wikidata returned {(int)response.StatusCode}.");
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return Parse(document.RootElement);
    }

    /// <summary>
    /// A label fit for a city picker: without diacritics (عَمَّان → عمان) or a disambiguation after a comma or in brackets,
    /// and null when it names an administrative area (محافظة إدلب) rather than the city, so the GeoNames guess is kept.
    /// </summary>
    public static string? Clean(string label)
    {
        var text = new string(label.Where(letter => letter is not (>= '\u064B' and <= '\u0652') and not '\u0670' and not '\u0640').ToArray());
        var cut = text.IndexOfAny(['،', ',', '(']);
        if (cut > 0) text = text[..cut];
        text = string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (text.Length < 2 || AreaPrefixes.Any(word => text.StartsWith(word + " ", StringComparison.Ordinal))) return null;
        return text;
    }

    /// <summary>One label per id; when two items share an id (a city and its municipality) the shorter label wins.</summary>
    public static Dictionary<int, string> Parse(JsonElement root)
    {
        var labels = new Dictionary<int, string>();
        if (!root.TryGetProperty("results", out var results) || !results.TryGetProperty("bindings", out var bindings)) return labels;
        foreach (var row in bindings.EnumerateArray())
        {
            if (!row.TryGetProperty("gn", out var gn) || !int.TryParse(gn.GetProperty("value").GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)) continue;
            if (!row.TryGetProperty("ar", out var ar) || ar.GetProperty("value").GetString() is not { Length: > 0 and <= 160 } label) continue;
            if (Clean(label) is not { } cleaned) continue;
            if (!labels.TryGetValue(id, out var current) || cleaned.Length < current.Length) labels[id] = cleaned;
        }
        return labels;
    }
}
