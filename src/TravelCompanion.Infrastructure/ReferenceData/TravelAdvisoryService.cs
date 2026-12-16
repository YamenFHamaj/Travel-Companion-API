using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelCompanion.Application.ReferenceData;
using TravelCompanion.Domain.ReferenceData;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.ReferenceData;

#pragma warning disable CA1848 // Logged at most once per refresh.

/// <summary>
/// Official travel advice from the UK Foreign, Commonwealth &amp; Development Office through the public gov.uk Content API
/// (Open Government Licence v3.0). Each country is fetched on first request and refreshed when older than 12 hours;
/// when gov.uk is unreachable the stored advice is returned as it is.
/// </summary>
public sealed partial class TravelAdvisoryService(AppDbContext database, HttpClient httpClient, TimeProvider timeProvider, ILogger<TravelAdvisoryService> logger) : ITravelAdvisoryService
{
    public const string Source = "UK Foreign, Commonwealth & Development Office (FCDO)";
    public const string Licence = "Contains public sector information licensed under the Open Government Licence v3.0";
    private const string ContentApi = "https://www.gov.uk/api/content/foreign-travel-advice";
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(12);
    private const int MaxSectionLength = 6000;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Sections a traveller needs; "getting help" and the summary page are left out.</summary>
    private static readonly string[] KeptSections = ["warnings-and-insurance", "safety-and-security", "local-laws-and-customs", "entry-requirements", "health"];

    /// <summary>Country names that differ between .NET region names and FCDO pages.</summary>
    private static readonly Dictionary<string, string> SlugOverrides = new(StringComparer.OrdinalIgnoreCase)
    {
        ["TR"] = "turkey", ["CZ"] = "czechia", ["FM"] = "federated-states-of-micronesia", ["MM"] = "myanmar", ["CD"] = "democratic-republic-of-the-congo", ["CG"] = "congo",
        ["CI"] = "cote-d-ivoire", ["KR"] = "south-korea", ["KP"] = "north-korea", ["PS"] = "palestine",
        ["US"] = "usa", ["GB"] = "", ["VA"] = "italy", ["MK"] = "north-macedonia", ["SZ"] = "eswatini", ["TL"] = "timor-leste",
        ["LA"] = "laos", ["VN"] = "vietnam", ["RU"] = "russia", ["SY"] = "syria", ["IR"] = "iran",
        ["BN"] = "brunei", ["BO"] = "bolivia", ["VE"] = "venezuela", ["TZ"] = "tanzania", ["MD"] = "moldova", ["CV"] = "cape-verde",
        ["GM"] = "the-gambia", ["BS"] = "the-bahamas", ["HK"] = "hong-kong", ["MO"] = "macao", ["TW"] = "taiwan", ["AE"] = "united-arab-emirates",
    };

    private static readonly SemaphoreSlim IndexLock = new(1, 1);
    private static Dictionary<string, string>? slugByName;
    private static DateTimeOffset slugsLoadedAt;

    public async Task<TravelAdvisoryModel?> GetAsync(string countryCode, CancellationToken cancellationToken)
    {
        var code = countryCode.Trim().ToUpperInvariant();
        var now = timeProvider.GetUtcNow();
        var stored = await database.TravelAdvisories.FirstOrDefaultAsync(item => item.CountryCode == code, cancellationToken);
        if (stored is not null && stored.IsFresh(now, MaxAge)) return ToModel(stored);

        try
        {
            var slug = stored?.SourceSlug ?? await FindSlugAsync(code, now, cancellationToken);
            if (string.IsNullOrEmpty(slug)) return stored is null ? null : ToModel(stored);
            using var document = await GetJsonAsync($"{ContentApi}/{slug}", cancellationToken);
            if (document is null) return stored is null ? null : ToModel(stored);
            var (statuses, sections, published) = Parse(document.RootElement);
            if (stored is null) { stored = new TravelAdvisory(code, slug, now); database.TravelAdvisories.Add(stored); }
            stored.Update(JsonSerializer.Serialize(statuses), JsonSerializer.Serialize(sections, Json), published, now);
            await database.SaveChangesAsync(cancellationToken);
            return ToModel(stored);
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or TaskCanceledException or DbUpdateException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(error, "FCDO travel advice unavailable for {CountryCode}; stored advice stays in use.", code);
            return stored is null ? null : ToModel(stored);
        }
    }

    public static (IReadOnlyList<string> Statuses, IReadOnlyList<TravelAdvisorySectionModel> Sections, DateTimeOffset? Published) Parse(JsonElement root)
    {
        var details = root.TryGetProperty("details", out var found) ? found : default;
        var statuses = details.ValueKind == JsonValueKind.Object && details.TryGetProperty("alert_status", out var alert) && alert.ValueKind == JsonValueKind.Array
            ? alert.EnumerateArray().Select(item => item.GetString()).OfType<string>().ToArray()
            : [];
        var sections = new List<TravelAdvisorySectionModel>();
        if (details.ValueKind == JsonValueKind.Object && details.TryGetProperty("parts", out var parts) && parts.ValueKind == JsonValueKind.Array)
            foreach (var part in parts.EnumerateArray())
            {
                var slug = part.TryGetProperty("slug", out var value) ? value.GetString() ?? string.Empty : string.Empty;
                if (!KeptSections.Contains(slug)) continue;
                var text = HtmlToText(part.TryGetProperty("body", out var body) ? body.GetString() ?? string.Empty : string.Empty);
                if (text.Length > MaxSectionLength) text = text[..text.LastIndexOf('\n', MaxSectionLength)].TrimEnd() + "\n…";
                sections.Add(new TravelAdvisorySectionModel(slug, part.TryGetProperty("title", out var title) ? title.GetString() ?? slug : slug, text));
            }
        DateTimeOffset? published = root.TryGetProperty("public_updated_at", out var updated) && DateTimeOffset.TryParse(updated.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at : null;
        return (statuses, sections, published);
    }

    /// <summary>The strongest advice against travel, as one of none, parts-essential, parts, whole-essential or whole.</summary>
    public static string Level(IReadOnlyCollection<string> statuses) =>
        statuses.Contains("avoid_all_travel_to_whole_country") ? "whole"
        : statuses.Contains("avoid_all_but_essential_travel_to_whole_country") ? "whole-essential"
        : statuses.Contains("avoid_all_travel_to_parts") ? "parts"
        : statuses.Contains("avoid_all_but_essential_travel_to_parts") ? "parts-essential"
        : "none";

    /// <summary>gov.uk HTML as plain paragraphs; list items start with "• ", headings stay on their own line.</summary>
    public static string HtmlToText(string html)
    {
        var text = BlockEnd().Replace(html, "\n");
        text = ListItem().Replace(text, "\n• ");
        text = Tag().Replace(text, string.Empty);
        text = WebUtility.HtmlDecode(text);
        var lines = text.Split('\n').Select(line => Spaces().Replace(line, " ").Trim()).Where(line => line.Length > 0 && line != "•");
        return string.Join('\n', lines);
    }

    private static TravelAdvisoryModel ToModel(TravelAdvisory advisory)
    {
        var statuses = JsonSerializer.Deserialize<string[]>(advisory.AlertStatuses) ?? [];
        var sections = JsonSerializer.Deserialize<TravelAdvisorySectionModel[]>(advisory.Sections, Json) ?? [];
        return new TravelAdvisoryModel(advisory.CountryCode, Level(statuses), statuses, sections, $"https://www.gov.uk/foreign-travel-advice/{advisory.SourceSlug}",
            Source, Licence, advisory.PublishedAtUtc, advisory.FetchedAtUtc);
    }

    private async Task<string?> FindSlugAsync(string code, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (SlugOverrides.TryGetValue(code, out var known)) return known;
        var country = await database.Countries.AsNoTracking().Where(item => item.Code == code).Select(item => item.EnglishName).FirstOrDefaultAsync(cancellationToken);
        if (country is null) return null;
        var slugs = await SlugsAsync(now, cancellationToken);
        return slugs.TryGetValue(Normalize(country), out var slug) ? slug : null;
    }

    /// <summary>FCDO country pages by normalised name and synonyms, loaded from the index once a day.</summary>
    private async Task<Dictionary<string, string>> SlugsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (slugByName is not null && now - slugsLoadedAt < TimeSpan.FromDays(1)) return slugByName;
        await IndexLock.WaitAsync(cancellationToken);
        try
        {
            if (slugByName is not null && now - slugsLoadedAt < TimeSpan.FromDays(1)) return slugByName;
            using var index = await GetJsonAsync(ContentApi, cancellationToken) ?? throw new HttpRequestException("FCDO index unavailable.");
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var child in index.RootElement.GetProperty("links").GetProperty("children").EnumerateArray())
            {
                if (!child.TryGetProperty("details", out var details) || !details.TryGetProperty("country", out var country)) continue;
                var slug = country.GetProperty("slug").GetString();
                if (string.IsNullOrEmpty(slug)) continue;
                map.TryAdd(Normalize(country.GetProperty("name").GetString() ?? slug), slug);
                map.TryAdd(Normalize(slug.Replace('-', ' ')), slug);
                if (country.TryGetProperty("synonyms", out var synonyms) && synonyms.ValueKind == JsonValueKind.Array)
                    foreach (var synonym in synonyms.EnumerateArray()) map.TryAdd(Normalize(synonym.GetString() ?? string.Empty), slug);
            }
            slugsLoadedAt = now;
            return slugByName = map;
        }
        finally { IndexLock.Release(); }
    }

    private async Task<JsonDocument?> GetJsonAsync(string url, CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync(url, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"gov.uk returned {(int)response.StatusCode}.");
        return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
    }

    private static string Normalize(string name)
    {
        var decomposed = name.Normalize(NormalizationForm.FormD);
        var letters = decomposed.Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark && (char.IsLetterOrDigit(letter) || letter == ' '));
        return string.Join(' ', new string(letters.ToArray()).ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)).Replace("THE ", string.Empty, StringComparison.Ordinal);
    }

    [GeneratedRegex(@"</(p|h[1-6]|div|ul|ol|tr)>|<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockEnd();
    [GeneratedRegex(@"<li[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex ListItem();
    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tag();
    [GeneratedRegex(@"[ \t ]+")]
    private static partial Regex Spaces();
}

#pragma warning restore CA1848
