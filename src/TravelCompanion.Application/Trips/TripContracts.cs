using System.Text.Json;

namespace TravelCompanion.Application.Trips;

public sealed record TripDestinationWriteModel(string CountryCode, string CityName, int Order);
public sealed record TripWriteModel(string Name, string CurrencyCode, DateOnly StartDate, int Days, int Adults, int Children, int Infants, int Women, int Men, decimal Budget, IReadOnlyCollection<TripDestinationWriteModel> Destinations);
public sealed record TripDestinationReadModel(Guid Id, string CountryCode, string CityName, int Order);
public sealed record TripReadModel(Guid Id, string Name, string CurrencyCode, DateOnly StartDate, int Days, int Adults, int Children, int Infants, int Women, int Men, decimal Budget, IReadOnlyCollection<TripDestinationReadModel> Destinations, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public sealed record TripStopModel(string Name, string? Time, string? Detail, string? Description, string? DurationText, string? Icon, decimal? Cost,
    decimal? Latitude, decimal? Longitude, string? MapQuery, string? TravelFromPrevious, bool IsOvernight, bool IsLocked, JsonElement? Extras);
public sealed record TripItineraryDayModel(int DayIndex, IReadOnlyList<TripStopModel> Stops);
public sealed record TripItineraryModel(int Version, IReadOnlyList<TripItineraryDayModel> Days);
public sealed record TripItineraryWriteModel(int ExpectedVersion, IReadOnlyList<TripItineraryDayModel> Days);

public enum TripItineraryUpdateStatus { Updated, NotFound, VersionConflict, DayOutOfRange }
public sealed record TripItineraryUpdateResult(TripItineraryUpdateStatus Status, int CurrentVersion, TripItineraryModel? Itinerary = null);

public interface ITripService
{
    Task<TripReadModel?> UpdateAsync(Guid userId, Guid tripId, TripWriteModel model, CancellationToken cancellationToken);
    Task<TripItineraryModel?> GetItineraryAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
    Task<TripItineraryUpdateResult> ReplaceItineraryAsync(Guid userId, Guid tripId, TripItineraryWriteModel model, CancellationToken cancellationToken);
    Task<TripReadModel> CreateAsync(Guid userId, TripWriteModel model, CancellationToken cancellationToken);
    Task<IReadOnlyList<TripReadModel>> GetForUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<TripReadModel?> GetByIdAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
}
