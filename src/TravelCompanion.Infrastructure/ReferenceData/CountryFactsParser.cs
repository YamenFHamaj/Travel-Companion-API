using System.Globalization;
using System.Text.Json;

namespace TravelCompanion.Infrastructure.ReferenceData;

/// <summary>Official languages and international calling code for one country.</summary>
public sealed record CountryFacts(string CountryCode, IReadOnlyList<string> LanguageNames, IReadOnlyList<string> LanguageCodes, string? CallingCode);

/// <summary>Reads the mledoze/countries dataset (an array of country objects with cca2, languages and idd).</summary>
public static class CountryFactsParser
{
    private static readonly Dictionary<string, string> TwoLetterByThreeLetter = CultureInfo.GetCultures(CultureTypes.NeutralCultures)
        .Where(culture => culture.TwoLetterISOLanguageName.Length == 2 && culture.ThreeLetterISOLanguageName.Length == 3)
        .GroupBy(culture => culture.ThreeLetterISOLanguageName, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(group => group.Key, group => group.First().TwoLetterISOLanguageName, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<CountryFacts> Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Array) throw new InvalidOperationException("Country dataset is not a JSON array.");
        var result = new List<CountryFacts>();
        foreach (var country in root.EnumerateArray())
        {
            if (!country.TryGetProperty("cca2", out var cca2) || cca2.ValueKind != JsonValueKind.String) continue;
            var code = cca2.GetString()!.Trim().ToUpperInvariant();
            if (code.Length != 2) continue;

            var names = new List<string>();
            var codes = new List<string>();
            if (country.TryGetProperty("languages", out var languages) && languages.ValueKind == JsonValueKind.Object)
                foreach (var language in languages.EnumerateObject())
                {
                    if (language.Value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(language.Value.GetString())) continue;
                    names.Add(language.Value.GetString()!.Trim());
                    codes.Add(ToLanguageTag(language.Name));
                }

            var callingCode = ReadCallingCode(country);
            if (names.Count == 0 && callingCode is null) continue;
            result.Add(new CountryFacts(code, names, codes, callingCode));
        }
        return result;
    }

    /// <summary>Uses the two-letter ISO 639-1 code when one exists so clients can localise the name; otherwise keeps the three-letter code.</summary>
    public static string ToLanguageTag(string threeLetterCode)
    {
        var normalized = threeLetterCode.Trim().ToLowerInvariant();
        return TwoLetterByThreeLetter.TryGetValue(normalized, out var twoLetter) ? twoLetter : normalized;
    }

    private static string? ReadCallingCode(JsonElement country)
    {
        if (!country.TryGetProperty("idd", out var idd) || idd.ValueKind != JsonValueKind.Object) return null;
        var root = idd.TryGetProperty("root", out var rootValue) && rootValue.ValueKind == JsonValueKind.String ? rootValue.GetString()?.Trim() : null;
        if (string.IsNullOrEmpty(root)) return null;
        // Countries sharing a root (e.g. +1) list many area-code suffixes; only a single suffix is part of the country code.
        var suffixes = idd.TryGetProperty("suffixes", out var suffixValue) && suffixValue.ValueKind == JsonValueKind.Array
            ? suffixValue.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!.Trim()).ToList()
            : [];
        return suffixes.Count == 1 ? root + suffixes[0] : root;
    }
}
