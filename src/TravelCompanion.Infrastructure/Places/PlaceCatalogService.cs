using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelCompanion.Application.Places;
using TravelCompanion.Domain.Places;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.Places;

#pragma warning disable CA1848 // Dedicated logging source generators are introduced with production observability.
#pragma warning disable CA1873 // Log arguments are cheap locals and properties.

/// <summary>
/// Database-first place lookup: a city's surroundings are imported from the source once, stored, and served
/// from PostgreSQL until they are a month old. When a refresh fails, the stored places are still returned.
/// </summary>
public sealed class PlaceCatalogService(AppDbContext database, IPlaceSource source, IGooglePlacesClient google, TimeProvider timeProvider, ILogger<PlaceCatalogService> logger) : IPlaceCatalog
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);
    public const decimal RadiusKm = 12m;
    private const int MaxPlaces = 150;

    /// <summary>Place IDs may be kept, but Google recommends refreshing them; re-checking twice a year is plenty.</summary>
    public static readonly TimeSpan GoogleCheckMaxAge = TimeSpan.FromDays(180);
    private const int GoogleChecksPerRequest = 60;
    private const int GoogleParallelChecks = 4;

    /// <summary>Limits concurrent imports so a burst of plans does not flood the public query service.</summary>
    private static readonly SemaphoreSlim ImportGate = new(2, 2);

    public async Task<CityPlacesResult> GetForCityAsync(string countryCode, string cityName, CancellationToken cancellationToken)
    {
        var code = countryCode.Trim().ToUpperInvariant();
        var name = cityName.Trim();
        var pattern = EscapeLikePattern(name);
        var city = await database.Cities.AsNoTracking()
            .Where(item => item.CountryCode == code && item.Latitude != null && item.Longitude != null && (EF.Functions.ILike(item.EnglishName, pattern) || item.ArabicName == name))
            .FirstOrDefaultAsync(cancellationToken);
        if (city is null) return new CityPlacesResult(CityPlacesStatus.CityNotFound, null);
        var latitude = city.Latitude!.Value;
        var longitude = city.Longitude!.Value;

        var now = timeProvider.GetUtcNow();
        var area = await database.PlaceAreas.AsNoTracking().FirstOrDefaultAsync(item => item.CityId == city.Id, cancellationToken);
        if (area is null || !area.IsFresh(now, MaxAge))
        {
            await ImportGate.WaitAsync(cancellationToken);
            try
            {
                // Another request may have imported this city while this one waited.
                area = await database.PlaceAreas.AsNoTracking().FirstOrDefaultAsync(item => item.CityId == city.Id, cancellationToken);
                if (area is null || !area.IsFresh(now, MaxAge)) area = await ImportAsync(city.Id, latitude, longitude, now, cancellationToken) ?? area;
            }
            finally
            {
                ImportGate.Release();
            }
        }

        if (area is null) return new CityPlacesResult(CityPlacesStatus.SourceUnavailable, null);
        if (google.IsConfigured) await CheckOnGoogleAsync(latitude, longitude, area.RadiusKm, now, cancellationToken);
        var places = await ReadNearbyAsync(latitude, longitude, area.RadiusKm, google.IsConfigured, cancellationToken);
        var verification = !google.IsConfigured ? "none" : places.All(place => place.GooglePlaceId is not null) ? "google" : "partial";
        return new CityPlacesResult(CityPlacesStatus.Found, new CityPlacesModel(city.CountryCode, city.EnglishName, latitude, longitude, source.Name, area.FetchedAtUtc, !area.IsFresh(now, MaxAge), places, verification));
    }

    private async Task<PlaceArea?> ImportAsync(Guid cityId, decimal latitude, decimal longitude, DateTimeOffset now, CancellationToken cancellationToken)
    {
        IReadOnlyList<PlaceCandidate> candidates;
        try
        {
            candidates = await source.FetchAsync(latitude, longitude, RadiusKm, cancellationToken);
        }
        catch (Exception error) when (error is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            var sourceName = source.Name;
            logger.LogWarning(error, "Place import from {Source} failed for city {CityId}; stored places stay in use.", sourceName, cityId);
            return null;
        }

        try
        {
            var ids = candidates.Select(item => item.ExternalId).Distinct(StringComparer.Ordinal).ToArray();
            var existing = await database.Places.Where(item => item.Source == source.Name && ids.Contains(item.ExternalId)).ToDictionaryAsync(item => item.ExternalId, StringComparer.Ordinal, cancellationToken);
            foreach (var candidate in candidates)
            {
                if (existing.TryGetValue(candidate.ExternalId, out var place))
                {
                    place.Update(candidate.EnglishName, candidate.ArabicName, candidate.Latitude, candidate.Longitude, candidate.Category, candidate.Popularity, now);
                    continue;
                }
                place = new Place(Guid.NewGuid(), candidate.ExternalId, source.Name, candidate.EnglishName, candidate.ArabicName, candidate.Latitude, candidate.Longitude, candidate.Category, candidate.Popularity, now);
                database.Places.Add(place);
                existing.Add(candidate.ExternalId, place);
            }

            var area = await database.PlaceAreas.FirstOrDefaultAsync(item => item.CityId == cityId, cancellationToken);
            if (area is null) database.PlaceAreas.Add(area = new PlaceArea(Guid.NewGuid(), cityId, RadiusKm, existing.Count, now));
            else area.MarkFetched(RadiusKm, existing.Count, now);
            await database.SaveChangesAsync(cancellationToken);
            var importedCount = existing.Count;
            var importedFrom = source.Name;
            logger.LogInformation("Imported {PlaceCount} places from {Source} for city {CityId}.", importedCount, importedFrom, cityId);
            return area;
        }
        catch (DbUpdateException error)
        {
            // Another API instance imported the same places at the same moment; its rows are as good as ours.
            logger.LogInformation(error, "Concurrent place import for city {CityId}; using the stored result.", cityId);
            database.ChangeTracker.Clear();
            return await database.PlaceAreas.AsNoTracking().FirstOrDefaultAsync(item => item.CityId == cityId, cancellationToken);
        }
    }

    /// <summary>City names are matched case-insensitively and literally, so % and _ in a name are not wildcards.</summary>
    private static string EscapeLikePattern(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);

    /// <summary>
    /// Matches the city's most documented unchecked places on Google Maps (free IDs-only lookups). A place Google
    /// cannot find near its coordinates is kept but no longer offered to the planner. Failures leave places unchecked.
    /// </summary>
    private async Task CheckOnGoogleAsync(decimal latitude, decimal longitude, decimal radiusKm, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var cutoff = now - GoogleCheckMaxAge;
        var (minLatitude, maxLatitude, minLongitude, maxLongitude) = GeoDistance.BoundingBox(latitude, longitude, radiusKm);
        var pending = await database.Places
            .Where(item => item.Latitude >= minLatitude && item.Latitude <= maxLatitude && item.Longitude >= minLongitude && item.Longitude <= maxLongitude
                && (item.GoogleCheckedAtUtc == null || item.GoogleCheckedAtUtc < cutoff))
            .OrderByDescending(item => item.Popularity)
            .Take(GoogleChecksPerRequest)
            .ToListAsync(cancellationToken);
        if (pending.Count == 0) return;

        using var gate = new SemaphoreSlim(GoogleParallelChecks);
        var checks = await Task.WhenAll(pending.Select(async place =>
        {
            await gate.WaitAsync(cancellationToken);
            try
            {
                return (Place: place, Checked: true, PlaceId: await google.FindPlaceIdAsync(place.EnglishName, place.Latitude, place.Longitude, cancellationToken));
            }
            catch (Exception error) when (error is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                var name = place.EnglishName;
                logger.LogWarning(error, "Google Places check failed for {PlaceName}; it stays unchecked.", name);
                return (Place: place, Checked: false, PlaceId: (string?)null);
            }
            finally
            {
                gate.Release();
            }
        }));

        foreach (var check in checks.Where(item => item.Checked)) check.Place.MarkGoogleChecked(check.PlaceId, now);
        await database.SaveChangesAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<NearbyPlaceModel>> ReadNearbyAsync(decimal latitude, decimal longitude, decimal radiusKm, bool googleConfigured, CancellationToken cancellationToken)
    {
        var (minLatitude, maxLatitude, minLongitude, maxLongitude) = GeoDistance.BoundingBox(latitude, longitude, radiusKm);
        var query = database.Places.AsNoTracking()
            .Where(item => item.Latitude >= minLatitude && item.Latitude <= maxLatitude && item.Longitude >= minLongitude && item.Longitude <= maxLongitude);
        // Places Google looked for and did not find are left out; unchecked ones stay until a check succeeds.
        if (googleConfigured) query = query.Where(item => item.GoogleCheckedAtUtc == null || item.GooglePlaceId != null);
        var rows = await query.ToListAsync(cancellationToken);
        return rows
            .Select(item => (Place: item, Distance: GeoDistance.Kilometers(latitude, longitude, item.Latitude, item.Longitude)))
            .Where(item => item.Distance <= (double)radiusKm)
            .OrderByDescending(item => item.Place.Popularity)
            .ThenBy(item => item.Distance)
            .Take(MaxPlaces)
            .Select(item => new NearbyPlaceModel(item.Place.ExternalId, item.Place.Source, item.Place.EnglishName, item.Place.ArabicName, item.Place.Latitude, item.Place.Longitude, item.Place.Category.ToString(), item.Place.Popularity, Math.Round(item.Distance, 2), item.Place.GooglePlaceId))
            .ToList();
    }
}

#pragma warning restore CA1873
#pragma warning restore CA1848
