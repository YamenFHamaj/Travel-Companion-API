using System.IO.Compression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TravelCompanion.Domain.ReferenceData;
using TravelCompanion.Infrastructure.Persistence;
using TravelCompanion.Application.Administration;

namespace TravelCompanion.Infrastructure.ReferenceData;

#pragma warning disable CA1848 // Dedicated logging source generators are introduced with production observability.
#pragma warning disable CA1873 // The count is only computed after a completed refresh.

/// <summary>
/// Imports a practical city catalog (population 15,000+) from the GeoNames open dataset.
/// The imported result is persisted in PostgreSQL; the public reference endpoint continues to
/// serve it through Redis, so the UI never calls the external provider directly.
/// </summary>
public sealed class CityReferenceRefreshWorker(IServiceScopeFactory scopeFactory, IHttpClientFactory httpClientFactory, ILogger<CityReferenceRefreshWorker> logger) : ScheduledReferenceWorker(scopeFactory, logger)
{
    protected override TimeSpan RefreshInterval => TimeSpan.FromDays(7);

    /// <summary>GeoNames names whose seeded city uses another name; without this the seeded city never gets coordinates and gets a duplicate.</summary>
    private static readonly Dictionary<string, string> GeoNamesAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["US:New York City"] = "New York",
        ["AE:Umm Al Quwain City"] = "Umm Al Quwain",
    };

    private const int WikidataBatchSize = 500;

    /// <summary>Places travellers pick as a destination that are too small (or not a town) for the GeoNames 15,000+ list.</summary>
    private static readonly (string Country, string English, string Arabic, decimal Latitude, decimal Longitude)[] TouristTowns =
    [
        ("AM", "Garni", "غارني", 40.1194m, 44.7300m),
        ("JO", "Petra", "البتراء", 30.3285m, 35.4444m),
        ("SA", "AlUla", "العلا", 26.6085m, 37.9232m),
        ("TR", "Cappadocia", "كابادوكيا", 38.6431m, 34.8289m),
    ];

    protected override async Task RefreshAsync(CancellationToken cancellationToken)
    {
        using var scope = ScopeFactory.CreateScope();
        var telemetry = scope.ServiceProvider.GetRequiredService<IWorkerTelemetry>();
        Guid? jobId = null;
        try
        {
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();
            jobId = await telemetry.StartJobAsync(nameof(CityReferenceRefreshWorker), "CityReferenceRefresh", "GeoNames, Wikidata", cancellationToken);
            var records = await DownloadAsync(cancellationToken);
            var supportedCountryCodes = await database.Countries.AsNoTracking().Select(country => country.Code).ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);
            var citiesWithPlaces = await database.PlaceAreas.AsNoTracking().Select(area => area.CityId).ToHashSetAsync(cancellationToken);
            var existing = await database.Cities.ToListAsync(cancellationToken);
            var byGeoNameId = existing.Where(city => city.GeoNameId is not null).ToDictionary(city => city.GeoNameId!.Value);
            var byName = new Dictionary<string, City>(StringComparer.OrdinalIgnoreCase);
            foreach (var city in existing) byName.TryAdd(Key(city.CountryCode, city.EnglishName), city);
            var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var refreshedCountryCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int added = 0, removed = 0;

            // Largest first, so when two places in a country share a name the bigger one gets it.
            foreach (var record in records.Where(item => supportedCountryCodes.Contains(item.CountryCode)).OrderByDescending(item => item.Population))
            {
                var city = byGeoNameId.GetValueOrDefault(record.GeoNameId) ?? FindByName(byName, record);
                if (!GeoNamesCityParser.IsListed(record.FeatureCode))
                {
                    // A city section such as Yerevan's Arabkir district, imported before sections were filtered out.
                    if (city is not null && !city.HasCuratedArabicName && !citiesWithPlaces.Contains(city.Id)) { database.Cities.Remove(city); removed++; refreshedCountryCodes.Add(city.CountryCode); }
                    continue;
                }
                var englishName = GeoNamesAliases.TryGetValue(Key(record.CountryCode, record.EnglishName), out var alias) ? alias : record.EnglishName;
                if (!claimed.Add(Key(record.CountryCode, englishName))) continue;
                if (city is null)
                {
                    if (byName.ContainsKey(Key(record.CountryCode, englishName))) continue;
                    city = new City(Guid.NewGuid(), record.CountryCode, englishName, englishName, record.Latitude, record.Longitude);
                    database.Cities.Add(city);
                    byName[Key(record.CountryCode, englishName)] = city;
                    added++;
                }
                else if (!string.Equals(city.EnglishName, englishName, StringComparison.Ordinal) && byName.TryGetValue(Key(record.CountryCode, englishName), out var other) && other != city)
                {
                    englishName = city.EnglishName; // another row already uses the ASCII spelling; keep this one's name
                }
                city.ApplyGeoNames(record.GeoNameId, englishName, record.Latitude, record.Longitude, record.Population);
                if (record.ArabicName is { } arabic && city.ArabicNameSource is CityNameSources.None) city.SetArabicName(arabic, CityNameSources.GeoNames);
                refreshedCountryCodes.Add(record.CountryCode);
            }
            foreach (var town in TouristTowns.Where(item => supportedCountryCodes.Contains(item.Country)))
            {
                if (byName.TryGetValue(Key(town.Country, town.English), out var city)) { if (city.Latitude is null) city.UpdateCoordinates(town.Latitude, town.Longitude); }
                else { database.Cities.Add(new City(Guid.NewGuid(), town.Country, town.English, town.Arabic, town.Latitude, town.Longitude)); added++; }
                refreshedCountryCodes.Add(town.Country);
            }
            await database.SaveChangesAsync(cancellationToken);

            var named = await AddWikidataArabicNamesAsync(database, cancellationToken);
            foreach (var countryCode in refreshedCountryCodes)
            {
                await cache.RemoveAsync(ReferenceDataService.CitiesCacheKey(countryCode, "ar"), cancellationToken);
                await cache.RemoveAsync(ReferenceDataService.CitiesCacheKey(countryCode, "en"), cancellationToken);
            }
            await telemetry.CompleteJobAsync(jobId.Value, $"Updated city catalog for {refreshedCountryCodes.Count} countries: {added} added, {removed} city sections removed, {named} Arabic names from Wikidata.", cancellationToken);
            logger.LogInformation("Reference city catalog refreshed for {CountryCount} countries ({Added} added, {Removed} removed, {Named} Arabic names).", refreshedCountryCodes.Count, added, removed, named);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception error)
        {
            try { if (jobId.HasValue) await telemetry.FailJobAsync(jobId.Value, error, CancellationToken.None); } catch { }
            logger.LogWarning(error, "Reference city refresh failed; stored city catalog remains active.");
        }
    }

    private static string Key(string countryCode, string name) => $"{countryCode}:{name}";

    private static City? FindByName(Dictionary<string, City> byName, GeoNamesCity record)
    {
        foreach (var name in new[] { record.EnglishName, record.Name })
        {
            var key = Key(record.CountryCode, name);
            if (GeoNamesAliases.TryGetValue(key, out var seeded)) key = Key(record.CountryCode, seeded);
            if (byName.TryGetValue(key, out var city) && city.GeoNameId is null) return city;
        }
        return null;
    }

    private async Task<List<GeoNamesCity>> DownloadAsync(CancellationToken cancellationToken)
    {
        using var response = await httpClientFactory.CreateClient("country-reference").GetAsync("https://download.geonames.org/export/dump/cities15000.zip", HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"GeoNames returned {(int)response.StatusCode}.");
        await using var archiveStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var archive = new ZipArchive(archiveStream, ZipArchiveMode.Read);
        var citiesFile = archive.GetEntry("cities15000.txt") ?? throw new InvalidOperationException("GeoNames archive did not contain cities15000.txt.");
        await using var citiesStream = citiesFile.Open();
        using var reader = new StreamReader(citiesStream);
        var records = new List<GeoNamesCity>();
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
            if (GeoNamesCityParser.Parse(line) is { } record) records.Add(record);
        if (records.Count < 1000) throw new InvalidOperationException($"GeoNames file had only {records.Count} cities.");
        return records;
    }

    /// <summary>
    /// Replaces guessed or missing Arabic names with the Arabic Wikidata label of the item that has the city's GeoNames id (CC0).
    /// Only cities without a curated or Wikidata name are asked for, so after the first run each refresh asks about new cities only.
    /// A failed batch is skipped; the guessed names stay until the next refresh.
    /// </summary>
    private async Task<int> AddWikidataArabicNamesAsync(AppDbContext database, CancellationToken cancellationToken)
    {
        var pending = await database.Cities.Where(city => city.GeoNameId != null && (city.ArabicNameSource == CityNameSources.None || city.ArabicNameSource == CityNameSources.GeoNames))
            .OrderByDescending(city => city.Population).ToListAsync(cancellationToken);
        var client = httpClientFactory.CreateClient("wikidata-names");
        var named = 0;
        foreach (var batch in pending.Chunk(WikidataBatchSize))
        {
            try
            {
                var labels = await WikidataArabicLabels.FetchAsync(client, batch.Select(city => city.GeoNameId!.Value), cancellationToken);
                foreach (var city in batch)
                    if (labels.TryGetValue(city.GeoNameId!.Value, out var label)) { city.SetArabicName(label, CityNameSources.Wikidata); named++; }
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (Exception error) when (error is HttpRequestException or System.Text.Json.JsonException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(error, "Wikidata Arabic names unavailable for a batch of {Count} cities; guessed names stay.", batch.Length);
            }
        }
        return named;
    }
}

#pragma warning restore CA1873
#pragma warning restore CA1848
