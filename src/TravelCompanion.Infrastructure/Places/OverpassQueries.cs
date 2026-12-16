using System.Globalization;
using System.Text;
using System.Text.Json;
using TravelCompanion.Application.Places;
using TravelCompanion.Domain.Places;

namespace TravelCompanion.Infrastructure.Places;

/// <summary>Overpass QL queries and result parsing, kept free of I/O so they can be unit tested.</summary>
public static class OverpassQueries
{
    private static readonly (string Tag, string Value, NearbyServiceKind Kind, bool NeedsName)[] AmenityTypes =
    [
        ("amenity", "restaurant", NearbyServiceKind.Food, true),
        ("amenity", "cafe", NearbyServiceKind.Food, true),
        ("amenity", "fast_food", NearbyServiceKind.Food, true),
        ("amenity", "hospital", NearbyServiceKind.Medical, true),
        ("amenity", "clinic", NearbyServiceKind.Medical, true),
        ("amenity", "doctors", NearbyServiceKind.Medical, true),
        ("amenity", "pharmacy", NearbyServiceKind.Medical, false),
        ("amenity", "bureau_de_change", NearbyServiceKind.Exchange, false),
        ("amenity", "bank", NearbyServiceKind.Exchange, true),
        ("leisure", "playground", NearbyServiceKind.Kids, false),
        ("leisure", "amusement_arcade", NearbyServiceKind.Kids, false),
        ("leisure", "water_park", NearbyServiceKind.Kids, false),
        ("tourism", "theme_park", NearbyServiceKind.Kids, true),
        ("tourism", "zoo", NearbyServiceKind.Kids, true),
        ("tourism", "aquarium", NearbyServiceKind.Kids, true),
        ("tourism", "hotel", NearbyServiceKind.Hotels, true),
        ("tourism", "hostel", NearbyServiceKind.Hotels, true),
        ("tourism", "guest_house", NearbyServiceKind.Hotels, true),
        ("tourism", "motel", NearbyServiceKind.Hotels, true),
        ("tourism", "apartment", NearbyServiceKind.Hotels, true)
    ];

    /// <summary>The "stars" tag as a number: "4", "4S" or "3.5" give 4, 4 and 3; anything else null.</summary>
    public static int? Stars(IReadOnlyDictionary<string, string> tags) =>
        tags.TryGetValue("stars", out var value) && value.Length > 0 && char.IsAsciiDigit(value[0]) && value[0] is >= '1' and <= '7' ? value[0] - '0' : null;

    /// <summary>The "fee" tag: yes or no; null when absent or unclear.</summary>
    public static bool? Fee(IReadOnlyDictionary<string, string> tags) =>
        tags.TryGetValue("fee", out var value) ? value.Trim().ToUpperInvariant() switch { "YES" => true, "NO" => false, _ => null } : null;

    public static string Amenities(decimal south, decimal west, decimal north, decimal east)
    {
        var box = Box(south, west, north, east);
        var query = new StringBuilder("[out:json][timeout:60];(");
        foreach (var tag in AmenityTypes.GroupBy(item => item.Tag))
            query.Append(CultureInfo.InvariantCulture, $"nwr[\"{tag.Key}\"~\"^({string.Join('|', tag.Select(item => item.Value))})$\"]({box});");
        return query.Append(");out center tags qt;").ToString();
    }

    public static string WikidataTagged(decimal south, decimal west, decimal north, decimal east) =>
        $"[out:csv(::type,::id,wikidata;false;\"|\")][timeout:60];nwr[\"wikidata\"]({Box(south, west, north, east)});out;";

    public static string NamedNear(IEnumerable<(decimal Latitude, decimal Longitude)> points, int radiusMeters)
    {
        var query = new StringBuilder("[out:json][timeout:60];(");
        foreach (var (latitude, longitude) in points)
            query.Append(CultureInfo.InvariantCulture, $"nwr(around:{radiusMeters},{latitude},{longitude})[\"name\"];");
        return query.Append(");out center tags;").ToString();
    }

    /// <summary>The traveller need an element serves, and its OpenStreetMap type, or null when it serves none (or lacks a name it needs).</summary>
    public static (NearbyServiceKind Kind, string Subtype)? Classify(IReadOnlyDictionary<string, string> tags)
    {
        foreach (var (tag, value, kind, needsName) in AmenityTypes)
        {
            if (!tags.TryGetValue(tag, out var actual) || actual != value) continue;
            if (needsName && !tags.ContainsKey("name")) return null;
            return (kind, value);
        }
        return null;
    }

    /// <summary>Overpass answers overload and internal errors with HTML, sometimes with status 200.</summary>
    public static bool LooksValid(string body, bool json)
    {
        var text = body.TrimStart();
        if (json) return text.StartsWith('{') && text.Contains("\"elements\"", StringComparison.Ordinal);
        return !text.StartsWith('<');
    }

    public static IReadOnlyList<MapFeature> ParseFeatures(JsonElement root)
    {
        if (!root.TryGetProperty("elements", out var elements) || elements.ValueKind != JsonValueKind.Array) return [];
        var features = new List<MapFeature>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in elements.EnumerateArray())
        {
            if (!element.TryGetProperty("type", out var type) || !element.TryGetProperty("id", out var id) || !id.TryGetInt64(out var number)) continue;
            var key = $"{type.GetString()}/{number.ToString(CultureInfo.InvariantCulture)}";
            var point = element.TryGetProperty("center", out var center) ? center : element;
            if (!point.TryGetProperty("lat", out var lat) || !point.TryGetProperty("lon", out var lon) || !lat.TryGetDecimal(out var latitude) || !lon.TryGetDecimal(out var longitude)) continue;
            if (!seen.Add(key)) continue;
            var tags = new Dictionary<string, string>(StringComparer.Ordinal);
            if (element.TryGetProperty("tags", out var tagElement) && tagElement.ValueKind == JsonValueKind.Object)
                foreach (var tag in tagElement.EnumerateObject())
                    if (tag.Value.ValueKind == JsonValueKind.String) tags[tag.Name] = tag.Value.GetString()!;
            features.Add(new MapFeature(key, Math.Round(latitude, 6), Math.Round(longitude, 6), tags));
        }
        return features;
    }

    /// <summary>Reads "type|id|Q123" lines; one element may carry several ids separated by semicolons.</summary>
    public static IReadOnlyDictionary<string, string> ParseWikidataCsv(string csv)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split('|');
            if (parts.Length < 3 || parts[0] is not ("node" or "way" or "relation") || !long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out _)) continue;
            foreach (var wikidataId in parts[2].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                result.TryAdd(wikidataId, $"{parts[0]}/{parts[1]}");
        }
        return result;
    }

    private static string Box(decimal south, decimal west, decimal north, decimal east) =>
        string.Create(CultureInfo.InvariantCulture, $"{Math.Round(south, 5)},{Math.Round(west, 5)},{Math.Round(north, 5)},{Math.Round(east, 5)}");
}

/// <summary>Decides whether an OpenStreetMap element is the same place as a Wikidata item, by name and distance.</summary>
public static class OsmNameMatcher
{
    public const int RadiusMeters = 250;

    /// <summary>Words that say what a place is rather than which one it is; sharing only these proves nothing.</summary>
    private static readonly HashSet<string> GenericWords = new(StringComparer.Ordinal)
    {
        "the", "and", "of", "de", "du", "la", "le", "les", "al", "el", "st", "saint", "san", "santa",
        "church", "mosque", "museum", "park", "garden", "square", "cathedral", "temple", "monastery", "palace", "castle", "tower", "bridge", "gate", "market", "house", "national", "old", "new",
        "جامع", "مسجد", "كنيسه", "كاتدرائيه", "متحف", "حديقه", "ساحه", "ميدان", "قصر", "قلعه", "برج", "جسر", "باب", "سوق", "دير", "بيت", "معبد", "الوطني", "القديس", "القديسه"
    };

    public static string Normalize(string value)
    {
        var text = value.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category == UnicodeCategory.NonSpacingMark || ch == 'ـ') continue; // accents, Arabic harakat and tatweel
            builder.Append(ch switch { 'أ' or 'إ' or 'آ' => 'ا', 'ة' => 'ه', 'ى' => 'ي', _ => char.IsLetterOrDigit(ch) ? ch : ' ' });
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    public static HashSet<string> DistinctiveWords(string? value, IReadOnlySet<string> excluded)
    {
        var words = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(value)) return words;
        foreach (var raw in Normalize(value).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            // Arabic names often fuse the article: "الأمير" and "أمير" are the same word.
            var word = raw.Length > 4 && raw.StartsWith("ال", StringComparison.Ordinal) ? raw[2..] : raw;
            if (word.Length > 2 && !GenericWords.Contains(raw) && !GenericWords.Contains(word) && !excluded.Contains(word) && !excluded.Contains(raw)) words.Add(word);
        }
        return words;
    }

    /// <summary>Words of the city's own name, which match almost everything in it ("Beirut Art Center" vs "Station Beirut").</summary>
    public static IReadOnlySet<string> CityWords(params string?[] cityNames)
    {
        var words = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in cityNames)
            if (!string.IsNullOrWhiteSpace(name))
                foreach (var word in Normalize(name).Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    words.Add(word);
                    if (word.StartsWith("ال", StringComparison.Ordinal) && word.Length > 4) words.Add(word[2..]);
                }
        return words;
    }

    /// <summary>The closest element within the radius that shares a distinctive name word with the place, or null.</summary>
    public static MapFeature? FindMatch(string englishName, string? arabicName, decimal latitude, decimal longitude, IEnumerable<MapFeature> features, IReadOnlySet<string> cityWords)
    {
        var placeWords = DistinctiveWords(englishName, cityWords);
        placeWords.UnionWith(DistinctiveWords(arabicName, cityWords));
        if (placeWords.Count == 0) return null;
        MapFeature? best = null;
        var bestDistance = double.MaxValue;
        foreach (var feature in features)
        {
            var distance = GeoDistance.Kilometers(latitude, longitude, feature.Latitude, feature.Longitude) * 1000;
            if (distance > RadiusMeters || distance >= bestDistance) continue;
            var names = feature.Tags.Where(tag => tag.Key is "name" or "alt_name" or "old_name" or "official_name" or "short_name" || tag.Key.StartsWith("name:", StringComparison.Ordinal)).Select(tag => tag.Value);
            if (!names.Any(name => DistinctiveWords(name, cityWords).Overlaps(placeWords))) continue;
            best = feature;
            bestDistance = distance;
        }
        return best;
    }
}
