using TravelCompanion.Domain.Places;

namespace TravelCompanion.Application.Places;

public sealed record NearbyPlaceModel(string ExternalId, string Source, string EnglishName, string? ArabicName, decimal Latitude, decimal Longitude, string Category, int Popularity, double DistanceKm);

public sealed record CityPlacesModel(string CountryCode, string CityName, decimal Latitude, decimal Longitude, string Source, DateTimeOffset FetchedAtUtc, bool Stale, IReadOnlyList<NearbyPlaceModel> Places);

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
