using TravelCompanion.Domain.Places;

namespace TravelCompanion.Application.Places;

public sealed record NearbyPlaceModel(string ExternalId, string Source, string EnglishName, string? ArabicName, decimal Latitude, decimal Longitude, string Category, int Popularity, double DistanceKm, string? OsmKey = null);

/// <param name="Verification">"openstreetmap" when every returned place was found on the OpenStreetMap map; "partial" when some could not be checked yet.</param>
public sealed record CityPlacesModel(string CountryCode, string CityName, decimal Latitude, decimal Longitude, string Source, DateTimeOffset FetchedAtUtc, bool Stale, IReadOnlyList<NearbyPlaceModel> Places, string Verification = "none");

public enum CityPlacesStatus
{
    Found,
    CityNotFound,
    SourceUnavailable
}

public sealed record CityPlacesResult(CityPlacesStatus Status, CityPlacesModel? Places);

/// <summary>A place as an external source describes it, before it is stored.</summary>
public sealed record PlaceCandidate(string ExternalId, string EnglishName, string? ArabicName, decimal Latitude, decimal Longitude, PlaceCategory Category, int Popularity);

/// <summary>Fetches notable places around a point from an external open data source.</summary>
public interface IPlaceSource
{
    string Name { get; }
    Task<IReadOnlyList<PlaceCandidate>> FetchAsync(decimal latitude, decimal longitude, decimal radiusKm, CancellationToken cancellationToken);
}

/// <summary>Returns stored places around a city, importing them from the source the first time (and again once they are old).</summary>
public interface IPlaceCatalog
{
    Task<CityPlacesResult> GetForCityAsync(string countryCode, string cityName, CancellationToken cancellationToken);
}

/// <summary>An amenity near a stop, read from stored OpenStreetMap data. Ratings are not part of OpenStreetMap.</summary>
public sealed record NearbyServiceModel(string? Name, string Subtype, string? Cuisine, string? OpeningHours, string? Phone, string? Website, decimal Latitude, decimal Longitude, double DistanceKm, string MapsUrl, string OsmUrl,
    int? Stars = null, bool? Fee = null, PriceEstimateModel? Price = null);

/// <summary>
/// An indicative price range, not a quote: a typical United States price for this kind of place scaled by the country's
/// World Bank price level and converted at the stored exchange rate.
/// </summary>
/// <param name="Unit">meal, drink, night (a double room) or visit (a consultation).</param>
public sealed record PriceEstimateModel(decimal Min, decimal Max, string Currency, decimal MinUsd, decimal MaxUsd, string Unit, string Basis);

/// <param name="Available">False when the map source could not be reached and nothing is stored for this area yet.</param>
public sealed record NearbyServicesResult(bool Available, string Source, IReadOnlyList<NearbyServiceModel> Places);

public interface INearbyServicesFinder
{
    Task<NearbyServicesResult> FindAsync(NearbyServiceKind kind, decimal latitude, decimal longitude, string language, CancellationToken cancellationToken);
}

/// <summary>An OpenStreetMap element as the map source returns it.</summary>
public sealed record MapFeature(string Key, decimal Latitude, decimal Longitude, IReadOnlyDictionary<string, string> Tags);

/// <summary>Reads OpenStreetMap data (through the Overpass API). Every call may fail when the public servers are busy.</summary>
public interface IMapDataSource
{
    Task<IReadOnlyList<MapFeature>> AmenitiesAsync(decimal south, decimal west, decimal north, decimal east, CancellationToken cancellationToken);

    /// <summary>Wikidata item id to OpenStreetMap element key for every element in the box that carries a wikidata tag.</summary>
    Task<IReadOnlyDictionary<string, string>> WikidataTaggedAsync(decimal south, decimal west, decimal north, decimal east, CancellationToken cancellationToken);

    /// <summary>Named elements within the radius of any of the points.</summary>
    Task<IReadOnlyList<MapFeature>> NamedFeaturesNearAsync(IReadOnlyList<(decimal Latitude, decimal Longitude)> points, int radiusMeters, CancellationToken cancellationToken);
}
