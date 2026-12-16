using System.Globalization;
using System.Text.RegularExpressions;

namespace TravelCompanion.Infrastructure.ReferenceData;

public sealed record GeoNamesCity(int GeoNameId, string CountryCode, string Name, string AsciiName, string? ArabicName, decimal? Latitude, decimal? Longitude, string FeatureCode, int Population)
{
    /// <summary>The name shown in English: the ASCII spelling (Hamah, not Ḩamāh) when GeoNames has one.</summary>
    public string EnglishName => string.IsNullOrWhiteSpace(AsciiName) ? Name : AsciiName;
}

/// <summary>Reads rows of the GeoNames cities15000 dump (tab separated, documented at download.geonames.org/export/dump).</summary>
public static partial class GeoNamesCityParser
{
    /// <summary>Feature codes that are not places a traveller picks: city sections, historical, abandoned or destroyed places.</summary>
    private static readonly HashSet<string> ExcludedFeatureCodes = new(StringComparer.Ordinal) { "PPLX", "PPLH", "PPLQ", "PPLW", "PPLCH" };

    /// <summary>Letters used in Persian, Urdu or Kurdish but not in Arabic.</summary>
    private const string NonArabicLetters = "پچژگکیۀڤڕۆێ";

    private static readonly string[] AdministrativeWords = ["إمارة", "امارة", "محافظة", "مدينة", "منطقة", "ولاية", "استان", "جزيرة", "بلدية", "مقاطعة", "قضاء", "ناحية"];

    public static bool IsListed(string featureCode) => !ExcludedFeatureCodes.Contains(featureCode);

    public static GeoNamesCity? Parse(string line)
    {
        var parts = line.Split('\t');
        if (parts.Length < 15 || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)) return null;
        var name = parts[1].Trim();
        var countryCode = parts[8].Trim().ToUpperInvariant();
        if (name.Length == 0 || countryCode.Length != 2) return null;
        decimal? latitude = decimal.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ? lat : null;
        decimal? longitude = decimal.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out var lng) ? lng : null;
        var population = int.TryParse(parts[14], NumberStyles.Integer, CultureInfo.InvariantCulture, out var people) ? people : 0;
        return new GeoNamesCity(id, countryCode, name, parts[2].Trim(), PickArabicName(parts[3]), latitude, longitude, parts[7].Trim(), population);
    }

    /// <summary>
    /// GeoNames lists alternate names without their language. Picks the most likely Arabic one: Arabic script only, no
    /// Persian or Kurdish letters, no administrative words (emirate of, governorate), preferring standard spelling
    /// (hamza forms and taa marbuta) and the shorter of equal candidates. Wikidata labels, when found, take precedence.
    /// </summary>
    public static string? PickArabicName(string alternateNames)
    {
        string? best = null;
        var bestScore = int.MinValue;
        foreach (var raw in alternateNames.Split(','))
        {
            var candidate = raw.Trim();
            if (candidate.Length < 2 || !ArabicOnly().IsMatch(candidate) || candidate.Any(NonArabicLetters.Contains)) continue;
            if (candidate.StartsWith("ئا", StringComparison.Ordinal)) continue; // Kurdish spelling
            var score = 0;
            if (AdministrativeWords.Any(word => candidate.Contains(word, StringComparison.Ordinal))) score -= 5;
            if (candidate.IndexOfAny(['أ', 'إ', 'آ', 'ء', 'ؤ', 'ة']) >= 0) score += 2;
            if (candidate.EndsWith('ى')) score -= 1;
            if (candidate.EndsWith('ه') && !candidate.EndsWith("الله", StringComparison.Ordinal)) score -= 1;
            score -= Math.Max(0, candidate.Split(' ').Length - 3);
            if (score > bestScore || (score == bestScore && best is not null && candidate.Length < best.Length))
            {
                best = candidate;
                bestScore = score;
            }
        }
        return bestScore < -2 ? null : best;
    }

    [GeneratedRegex(@"^[ء-يٱ \-]+$")]
    private static partial Regex ArabicOnly();
}
