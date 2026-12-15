using System.IO.Compression;
using System.Globalization;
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

    /// <summary>GeoNames names whose seeded city uses a shorter name; without this the seeded city never gets coordinates and gets a duplicate.</summary>
    private static readonly Dictionary<string, string> GeoNamesAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["US:New York City"] = "New York",
        ["AE:Umm Al Quwain City"] = "Umm Al Quwain",
    };

    protected override async Task RefreshAsync(CancellationToken cancellationToken)
    {
        using var scope = ScopeFactory.CreateScope();
        var telemetry = scope.ServiceProvider.GetRequiredService<IWorkerTelemetry>();
        Guid? jobId = null;
        try
        {
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();
            jobId = await telemetry.StartJobAsync(nameof(CityReferenceRefreshWorker), "CityReferenceRefresh", "GeoNames", cancellationToken);
            using var response = await httpClientFactory.CreateClient("country-reference").GetAsync("https://download.geonames.org/export/dump/cities15000.zip", HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode) throw new HttpRequestException($"GeoNames returned {(int)response.StatusCode}.");
            var supportedCountryCodes = await database.Countries.AsNoTracking().Select(country => country.Code).ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);
            var existing = await database.Cities.ToListAsync(cancellationToken);
            var existingCities = existing.ToDictionary(city => $"{city.CountryCode}:{city.EnglishName}", StringComparer.OrdinalIgnoreCase);
            var refreshedCountryCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            await using var archiveStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var archive = new ZipArchive(archiveStream, ZipArchiveMode.Read);
            var citiesFile = archive.GetEntry("cities15000.txt");
            if (citiesFile is null) throw new InvalidOperationException("GeoNames archive did not contain cities15000.txt.");
            await using var citiesStream = citiesFile.Open();
            using var reader = new StreamReader(citiesStream);
            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                var parts = line.Split('\t');
                if (parts.Length < 15) continue;
                var city = parts[1].Trim();
                var countryCode = parts[8].Trim().ToUpperInvariant();
                if (string.IsNullOrWhiteSpace(city) || string.IsNullOrWhiteSpace(countryCode) || !supportedCountryCodes.Contains(countryCode)) continue;
                decimal? latitude = decimal.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedLatitude) ? parsedLatitude : null;
                decimal? longitude = decimal.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedLongitude) ? parsedLongitude : null;
                var key = $"{countryCode}:{(GeoNamesAliases.TryGetValue($"{countryCode}:{city}", out var seedName) ? seedName : city)}";
                if (existingCities.TryGetValue(key, out var existingCity))
                {
                    existingCity.UpdateCoordinates(latitude, longitude);
                    refreshedCountryCodes.Add(countryCode);
                    continue;
                }

                var newCity = new City(Guid.NewGuid(), countryCode, city, city, latitude, longitude);
                database.Cities.Add(newCity);
                existingCities.Add(key, newCity);
                refreshedCountryCodes.Add(countryCode);
            }

            if (database.ChangeTracker.HasChanges()) await database.SaveChangesAsync(cancellationToken);
            foreach (var countryCode in refreshedCountryCodes)
            {
                await cache.RemoveAsync($"reference:cities:{countryCode}:ar", cancellationToken);
                await cache.RemoveAsync($"reference:cities:{countryCode}:en", cancellationToken);
            }
            await telemetry.CompleteJobAsync(jobId.Value, $"Updated city catalog for {refreshedCountryCodes.Count} countries.", cancellationToken);
            logger.LogInformation("Reference city catalog refreshed for {CountryCount} countries.", refreshedCountryCodes.Count);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception error)
        {
            try { if (jobId.HasValue) await telemetry.FailJobAsync(jobId.Value, error, CancellationToken.None); } catch { }
            logger.LogWarning(error, "Reference city refresh failed; stored city catalog remains active.");
        }
    }
}

#pragma warning restore CA1873
#pragma warning restore CA1848
