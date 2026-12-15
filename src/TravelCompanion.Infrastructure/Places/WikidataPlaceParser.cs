using System.Globalization;
using System.Text;
using System.Text.Json;
using TravelCompanion.Domain.Places;

namespace TravelCompanion.Infrastructure.Places;

/// <summary>An item from the nearby query, before its Wikidata types are mapped to a category.</summary>
public sealed record WikidataItem(string Id, string? EnglishName, string? ArabicName, decimal Latitude, decimal Longitude, int Sitelinks, IReadOnlyList<string> TypeIds);

/// <summary>Builds the Wikidata SPARQL queries and reads their JSON results. Kept free of I/O so it can be unit tested.</summary>
public static class WikidataPlaceParser
{
    /// <summary>
    /// Wikidata classes a traveller would visit, in priority order: an item that is both a church and a
    /// tourist attraction is a religious site, and a zoo inside a park is a family outing.
    /// </summary>
    private static readonly (PlaceCategory Category, string[] ClassIds)[] CategoryClasses =
    [
        (PlaceCategory.Family, ["Q43501", "Q194195", "Q2281788"]),          // zoo, amusement park, public aquarium
        (PlaceCategory.Museum, ["Q33506", "Q1007870", "Q2087181"]),         // museum, art gallery, historic house museum
        (PlaceCategory.Religious, ["Q16970", "Q44539", "Q32815", "Q44613"]), // church building, temple, mosque, monastery
        (PlaceCategory.Historic, ["Q839954", "Q23413", "Q57821"]),          // archaeological site, castle, fortification
        (PlaceCategory.Park, ["Q22698", "Q1107656"]),                       // park, garden
        (PlaceCategory.Nature, ["Q179049"]),                                // nature reserve
        (PlaceCategory.Shopping, ["Q37654", "Q11315"]),                     // market, shopping center
        (PlaceCategory.Entertainment, ["Q24354", "Q1060829"]),              // theatre building, concert hall
        (PlaceCategory.Landmark, ["Q1440300", "Q4989906", "Q570116", "Q483453"]), // observation tower, monument, tourist attraction, fountain
        (PlaceCategory.Square, ["Q174782"])                                 // square
    ];

    /// <summary>
    /// Classes that rule an item out even when it is also, say, an archaeological site: a whole city or region is
    /// where the trip goes, not a stop in it (Homs and Latakia are both ancient cities and modern cities).
    /// </summary>
    private static readonly string[] ExcludedClassIds = ["Q486972", "Q56061"]; // human settlement, administrative territorial entity

    public static IEnumerable<string> KnownClassIds => CategoryClasses.SelectMany(entry => entry.ClassIds).Concat(ExcludedClassIds);

    /// <summary>Items with coordinates near a point that have at least a few Wikipedia articles, most documented first. Demolished places are skipped.</summary>
    public static string NearbyItemsQuery(decimal latitude, decimal longitude, decimal radiusKm, int limit) => string.Create(CultureInfo.InvariantCulture, $$"""
        SELECT ?item ?coord ?sitelinks (GROUP_CONCAT(DISTINCT STRAFTER(STR(?type), "entity/"); separator=",") AS ?types) (SAMPLE(?en) AS ?labelEn) (SAMPLE(?mul) AS ?labelMul) (SAMPLE(?ar) AS ?labelAr) WHERE {
          SERVICE wikibase:around {
            ?item wdt:P625 ?coord .
            bd:serviceParam wikibase:center "Point({{longitude}} {{latitude}})"^^geo:wktLiteral .
            bd:serviceParam wikibase:radius "{{radiusKm}}" .
          }
          ?item wikibase:sitelinks ?sitelinks .
          FILTER(?sitelinks >= 3)
          FILTER NOT EXISTS { ?item wdt:P576 [] }
          ?item wdt:P31 ?type .
          OPTIONAL { ?item rdfs:label ?en FILTER(LANG(?en) = "en") }
          OPTIONAL { ?item rdfs:label ?mul FILTER(LANG(?mul) = "mul") }
          OPTIONAL { ?item rdfs:label ?ar FILTER(LANG(?ar) = "ar") }
        }
        GROUP BY ?item ?coord ?sitelinks
        ORDER BY DESC(?sitelinks)
        LIMIT {{limit}}
        """);

    /// <summary>Which of the known traveller classes each type belongs to. Resolving types separately keeps the nearby query fast in dense cities.</summary>
    public static string TypeClassesQuery(IEnumerable<string> typeIds)
    {
        var values = new StringBuilder();
        foreach (var typeId in typeIds.Where(IsItemId).Distinct(StringComparer.Ordinal)) values.Append(" wd:").Append(typeId);
        var classes = string.Join(' ', KnownClassIds.Select(id => "wd:" + id));
        return $$"""
            SELECT ?t (GROUP_CONCAT(DISTINCT STRAFTER(STR(?class), "entity/"); separator=",") AS ?classes) WHERE {
              VALUES ?t {{{values}} }
              VALUES ?class { {{classes}} }
              ?t wdt:P279* ?class .
            }
            GROUP BY ?t
            """;
    }

    public static IReadOnlyList<WikidataItem> ParseItems(JsonElement root)
    {
        var items = new List<WikidataItem>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in Bindings(root))
        {
            var id = EntityId(Value(row, "item"));
            var point = ParsePoint(Value(row, "coord"));
            // An item with several coordinates appears once per coordinate; the first (most documented) row wins.
            if (id is null || point is null || !seen.Add(id)) continue;
            var englishName = Value(row, "labelEn") ?? Value(row, "labelMul");
            var arabicName = Value(row, "labelAr");
            if (string.IsNullOrWhiteSpace(englishName) && string.IsNullOrWhiteSpace(arabicName)) continue;
            var sitelinks = int.TryParse(Value(row, "sitelinks"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) ? count : 0;
            var types = (Value(row, "types") ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(IsItemId).ToArray();
            items.Add(new WikidataItem(id, englishName, arabicName, point.Value.Latitude, point.Value.Longitude, sitelinks, types));
        }
        return items;
    }

    public static IReadOnlyDictionary<string, string[]> ParseTypeClasses(JsonElement root)
    {
        var result = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var row in Bindings(root))
        {
            var typeId = EntityId(Value(row, "t"));
            if (typeId is null) continue;
            result[typeId] = (Value(row, "classes") ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }
        return result;
    }

    /// <summary>The category for a set of known classes, or null when none is a place a traveller would visit (stadiums, offices, streets) or the item is a whole settlement.</summary>
    public static PlaceCategory? Classify(IEnumerable<string> classIds)
    {
        var set = classIds.ToHashSet(StringComparer.Ordinal);
        if (ExcludedClassIds.Any(set.Contains)) return null;
        foreach (var (category, ids) in CategoryClasses)
            if (ids.Any(set.Contains)) return category;
        return null;
    }

    /// <summary>Reads a WKT point such as "Point(44.5136 40.1811)" (longitude first).</summary>
    public static (decimal Latitude, decimal Longitude)? ParsePoint(string? wkt)
    {
        if (string.IsNullOrWhiteSpace(wkt)) return null;
        var start = wkt.IndexOf('(', StringComparison.Ordinal);
        var end = wkt.IndexOf(')', StringComparison.Ordinal);
        if (start < 0 || end <= start) return null;
        var parts = wkt[(start + 1)..end].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2
            || !decimal.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var longitude)
            || !decimal.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var latitude)
            || latitude is < -90m or > 90m || longitude is < -180m or > 180m) return null;
        return (Math.Round(latitude, 6), Math.Round(longitude, 6));
    }

    private static JsonElement[] Bindings(JsonElement root) =>
        root.TryGetProperty("results", out var results) && results.TryGetProperty("bindings", out var bindings) && bindings.ValueKind == JsonValueKind.Array
            ? [.. bindings.EnumerateArray()]
            : [];

    private static string? Value(JsonElement row, string name) =>
        row.TryGetProperty(name, out var cell) && cell.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? EntityId(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri)) return null;
        var id = uri[(uri.LastIndexOf('/') + 1)..];
        return IsItemId(id) ? id : null;
    }

    private static bool IsItemId(string value) => value.Length > 1 && value[0] == 'Q' && value.AsSpan(1).IndexOfAnyExceptInRange('0', '9') < 0;
}
