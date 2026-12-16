using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelCompanion.Application.Places;
using TravelCompanion.Domain.Places;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.Places;

#pragma warning disable CA1848 // Dedicated logging source generators are introduced with production observability.
#pragma warning disable CA1873 // Log arguments are cheap locals.

/// <summary>
/// Restaurants, medical care, exchange offices, kids' places and hotels around a stop, from OpenStreetMap. The map is cut
/// into ~2 km tiles; a tile is imported once (one Overpass query) and then served from PostgreSQL for a month.
/// </summary>
public sealed class NearbyServicesFinder(AppDbContext database, IMapDataSource map, TimeProvider timeProvider, ILogger<NearbyServicesFinder> logger) : INearbyServicesFinder
{
    public const string SourceName = "openstreetmap";
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);
    public const decimal SearchRadiusKm = 1.2m;
    /// <summary>Hotels are fewer than restaurants; a wider circle still finds several.</summary>
    public const decimal HotelSearchRadiusKm = 2m;
    private const int MaxResults = 8;

    public async Task<NearbyServicesResult> FindAsync(NearbyServiceKind kind, decimal latitude, decimal longitude, string language, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var radiusKm = kind == NearbyServiceKind.Hotels ? HotelSearchRadiusKm : SearchRadiusKm;
        var tiles = MapTiles.Covering(latitude, longitude, radiusKm);
        var keys = tiles.Select(tile => tile.Key).ToArray();
        var stored = await database.MapAmenityTiles.Where(tile => keys.Contains(tile.Key)).ToDictionaryAsync(tile => tile.Key, StringComparer.Ordinal, cancellationToken);
        var missing = tiles.Where(tile => !stored.TryGetValue(tile.Key, out var known) || !known.IsFresh(now, MaxAge)).ToList();

        // When the map source is down, whatever is stored for the area is still served; only an area with nothing stored is unavailable.
        var incomplete = missing.Count > 0 && !await ImportAsync(missing, stored, now, cancellationToken) && missing.Any(tile => !stored.ContainsKey(tile.Key));

        var (minLatitude, maxLatitude, minLongitude, maxLongitude) = GeoDistance.BoundingBox(latitude, longitude, radiusKm);
        var rows = await database.MapAmenities.AsNoTracking()
            .Where(item => item.Kind == kind && item.Latitude >= minLatitude && item.Latitude <= maxLatitude && item.Longitude >= minLongitude && item.Longitude <= maxLongitude)
            .ToListAsync(cancellationToken);
        var nearby = rows
            .Select(item => (Amenity: item, Distance: GeoDistance.Kilometers(latitude, longitude, item.Latitude, item.Longitude)))
            .Where(item => item.Distance <= (double)radiusKm)
            .ToList();
        if (incomplete && nearby.Count == 0) return new NearbyServicesResult(false, SourceName, []);
        var prices = await PriceContextAsync(latitude, longitude, cancellationToken);
        return new NearbyServicesResult(true, SourceName, Pick(kind, nearby).Select(item => ToModel(item.Amenity, item.Distance, language, prices)).ToList());
    }

    /// <summary>The price level and currency of the country the point is in, taken from the nearest stored city.</summary>
    private async Task<PriceContext?> PriceContextAsync(decimal latitude, decimal longitude, CancellationToken cancellationToken)
    {
        var (minLatitude, maxLatitude, minLongitude, maxLongitude) = GeoDistance.BoundingBox(latitude, longitude, 60m);
        var cities = await database.Cities.AsNoTracking()
            .Where(city => city.Latitude >= minLatitude && city.Latitude <= maxLatitude && city.Longitude >= minLongitude && city.Longitude <= maxLongitude)
            .Select(city => new { city.CountryCode, Latitude = city.Latitude!.Value, Longitude = city.Longitude!.Value })
            .ToListAsync(cancellationToken);
        var countryCode = cities.OrderBy(city => GeoDistance.Kilometers(latitude, longitude, city.Latitude, city.Longitude)).Select(city => city.CountryCode).FirstOrDefault();
        if (countryCode is null) return null;
        var country = await database.Countries.AsNoTracking().Where(item => item.Code == countryCode).Select(item => new { item.PriceLevel, item.CurrencyCode }).FirstOrDefaultAsync(cancellationToken);
        if (country?.PriceLevel is null) return null;
        var rate = await database.ExchangeRates.AsNoTracking().Where(item => item.QuoteCurrency == country.CurrencyCode).Select(item => (decimal?)item.UnitsPerUsd).FirstOrDefaultAsync(cancellationToken);
        return new PriceContext(country.PriceLevel.Value, country.CurrencyCode, rate ?? 0m);
    }

    /// <summary>
    /// Nearest first, but the most useful kinds lead: hospitals and clinics before pharmacies, exchange offices before
    /// banks, so the first cards are what a traveller most likely needs.
    /// </summary>
    public static IEnumerable<(MapAmenity Amenity, double Distance)> Pick(NearbyServiceKind kind, IReadOnlyList<(MapAmenity Amenity, double Distance)> nearby)
    {
        var byDistance = nearby.OrderBy(item => item.Distance).ToList();
        string[] leading = kind switch
        {
            NearbyServiceKind.Medical => ["hospital", "clinic"],
            NearbyServiceKind.Exchange => ["bureau_de_change"],
            _ => []
        };
        var first = byDistance.Where(item => leading.Contains(item.Amenity.Subtype)).Take(kind == NearbyServiceKind.Exchange ? MaxResults : 3).ToList();
        return first.Concat(byDistance.Where(item => !first.Contains(item))).Take(MaxResults);
    }

    private async Task<bool> ImportAsync(List<MapTile> missing, Dictionary<string, MapAmenityTile> stored, DateTimeOffset now, CancellationToken cancellationToken)
    {
        IReadOnlyList<MapFeature> features;
        try
        {
            features = await map.AmenitiesAsync(missing.Min(tile => tile.South), missing.Min(tile => tile.West), missing.Max(tile => tile.North), missing.Max(tile => tile.East), cancellationToken);
        }
        catch (HttpRequestException error)
        {
            var tileCount = missing.Count;
            logger.LogWarning(error, "OpenStreetMap amenities unavailable for {TileCount} tiles; stored data stays in use.", tileCount);
            return false;
        }

        try
        {
            var classified = features
                .Select(feature => (Feature: feature, Type: OverpassQueries.Classify(feature.Tags)))
                .Where(item => item.Type is not null)
                .ToList();
            var featureKeys = classified.Select(item => item.Feature.Key).ToArray();
            var existing = await database.MapAmenities.Where(item => featureKeys.Contains(item.OsmKey)).ToDictionaryAsync(item => item.OsmKey, StringComparer.Ordinal, cancellationToken);
            foreach (var (feature, type) in classified)
            {
                if (!existing.TryGetValue(feature.Key, out var amenity))
                {
                    amenity = new MapAmenity(Guid.NewGuid(), feature.Key, type!.Value.Kind, type.Value.Subtype, feature.Latitude, feature.Longitude, now);
                    database.MapAmenities.Add(amenity);
                    existing.Add(feature.Key, amenity);
                }
                var tags = feature.Tags;
                amenity.Update(type!.Value.Kind, type.Value.Subtype, Tag(tags, "name"), Tag(tags, "name:ar"), Tag(tags, "name:en"), feature.Latitude, feature.Longitude,
                    Tag(tags, "cuisine"), Tag(tags, "opening_hours"), Tag(tags, "phone") ?? Tag(tags, "contact:phone"), Tag(tags, "website") ?? Tag(tags, "contact:website"), now);
                amenity.SetDetails(OverpassQueries.Stars(tags), OverpassQueries.Fee(tags));
            }

            foreach (var tile in missing)
            {
                var count = classified.Count(item => tile.Contains(item.Feature.Latitude, item.Feature.Longitude));
                if (stored.TryGetValue(tile.Key, out var known)) known.MarkFetched(count, now);
                else database.MapAmenityTiles.Add(stored[tile.Key] = new MapAmenityTile(Guid.NewGuid(), tile.Key, count, now));
            }
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException error)
        {
            // Another request imported the same tile at the same moment; its rows are as good as ours.
            logger.LogInformation(error, "Concurrent amenity import; using the stored result.");
            database.ChangeTracker.Clear();
            return true;
        }
    }

    private static NearbyServiceModel ToModel(MapAmenity amenity, double distanceKm, string language, PriceContext? prices)
    {
        var name = language == "en" ? amenity.EnglishName ?? amenity.Name : amenity.ArabicName ?? amenity.Name;
        var point = string.Create(CultureInfo.InvariantCulture, $"{amenity.Latitude},{amenity.Longitude}");
        var mapsUrl = name is null
            ? $"https://www.google.com/maps/search/?api=1&query={point}"
            : $"https://www.google.com/maps/search/{Uri.EscapeDataString(amenity.Name ?? name)}/@{point},18z";
        return new NearbyServiceModel(name, amenity.Subtype, amenity.Cuisine, amenity.OpeningHours, amenity.Phone, SafeWebsite(amenity.Website),
            amenity.Latitude, amenity.Longitude, Math.Round(distanceKm, 2), mapsUrl, $"https://www.openstreetmap.org/{amenity.OsmKey}",
            amenity.Stars, amenity.Fee, PriceEstimator.Estimate(amenity.Subtype, amenity.Stars, amenity.Fee, prices));
    }

    /// <summary>Only http(s) links are passed on; map data is user-contributed.</summary>
    private static string? SafeWebsite(string? website) =>
        Uri.TryCreate(website, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) ? uri.ToString() : null;

    private static string? Tag(IReadOnlyDictionary<string, string> tags, string key) => tags.TryGetValue(key, out var value) ? value : null;
}

/// <summary>A cell of the fixed amenity grid.</summary>
public sealed record MapTile(string Key, decimal South, decimal West, decimal North, decimal East)
{
    public bool Contains(decimal latitude, decimal longitude) => latitude >= South && latitude < North && longitude >= West && longitude < East;
}

public static class MapTiles
{
    /// <summary>Every tile that overlaps the circle around the point.</summary>
    public static IReadOnlyList<MapTile> Covering(decimal latitude, decimal longitude, decimal radiusKm)
    {
        var size = MapAmenityTile.SizeDegrees;
        var (minLatitude, maxLatitude, minLongitude, maxLongitude) = GeoDistance.BoundingBox(latitude, longitude, radiusKm);
        var tiles = new List<MapTile>();
        for (var row = (long)Math.Floor(minLatitude / size); row <= (long)Math.Floor(maxLatitude / size); row++)
            for (var column = (long)Math.Floor(minLongitude / size); column <= (long)Math.Floor(maxLongitude / size); column++)
                tiles.Add(new MapTile(string.Create(CultureInfo.InvariantCulture, $"{row}:{column}"), row * size, column * size, (row + 1) * size, (column + 1) * size));
        return tiles;
    }
}

#pragma warning restore CA1873
#pragma warning restore CA1848
