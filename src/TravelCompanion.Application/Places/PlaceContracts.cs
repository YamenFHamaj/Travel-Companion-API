using TravelCompanion.Domain.Places;

namespace TravelCompanion.Application.Places;

public sealed record NearbyPlaceModel(string ExternalId, string Source, string EnglishName, string? ArabicName, decimal Latitude, decimal Longitude, string Category, int Popularity, double DistanceKm, string? GooglePlaceId = null);

/// <param name="Verification">"google" when every returned place was matched on Google Maps; "none" when no Google key is configured.</param>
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

/// <summary>What a traveller looks for around a stop.</summary>
public enum NearbyServiceKind
{
    Food,
    Medical,
    Exchange,
    Kids
}

/// <summary>A live Google Maps result. Google does not allow storing these details, so they are never saved.</summary>
public sealed record NearbyServiceModel(string Name, string? Address, double? Rating, int? RatingCount, string? PriceLevel, bool? OpenNow, decimal Latitude, decimal Longitude, double DistanceKm, string MapsUrl);

public sealed record NearbyServicesResult(bool Available, string Source, IReadOnlyList<NearbyServiceModel> Places);

/// <summary>Google Places (New) calls. Finding a place ID uses the free IDs-only text search.</summary>
public interface IGooglePlacesClient
{
    bool IsConfigured { get; }

    /// <summary>The Google place ID of a place with this name within about 500 m of the point, or null when Google has none.</summary>
    Task<string?> FindPlaceIdAsync(string name, decimal latitude, decimal longitude, CancellationToken cancellationToken);

    Task<IReadOnlyList<NearbyServiceModel>> SearchNearbyAsync(NearbyServiceKind kind, decimal latitude, decimal longitude, string language, CancellationToken cancellationToken);
}

public interface INearbyServicesFinder
{
    Task<NearbyServicesResult> FindAsync(NearbyServiceKind kind, decimal latitude, decimal longitude, string language, CancellationToken cancellationToken);
}
