namespace TravelCompanion.Application.Trips;

public sealed record TripDestinationWriteModel(string CountryCode, string CityName, int Order);
public sealed record TripWriteModel(string Name, string CurrencyCode, DateOnly StartDate, int Days, int Adults, int Children, int Infants, int Women, int Men, decimal Budget, IReadOnlyCollection<TripDestinationWriteModel> Destinations);
public sealed record TripDestinationReadModel(Guid Id, string CountryCode, string CityName, int Order);
public sealed record TripReadModel(Guid Id, string Name, string CurrencyCode, DateOnly StartDate, int Days, int Adults, int Children, int Infants, int Women, int Men, decimal Budget, IReadOnlyCollection<TripDestinationReadModel> Destinations, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public interface ITripService
{
    Task<TripReadModel> CreateAsync(Guid userId, TripWriteModel model, CancellationToken cancellationToken);
    Task<IReadOnlyList<TripReadModel>> GetForUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<TripReadModel?> GetByIdAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
}
