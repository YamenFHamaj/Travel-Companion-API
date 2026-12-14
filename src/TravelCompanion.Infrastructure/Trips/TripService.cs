using Microsoft.EntityFrameworkCore;
using TravelCompanion.Application.Trips;
using TravelCompanion.Domain.Trips;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.Trips;

public sealed class TripService(AppDbContext database, TimeProvider timeProvider) : ITripService
{
    public async Task<TripReadModel> CreateAsync(Guid userId, TripWriteModel model, CancellationToken cancellationToken)
    {
        var trip = new Trip(Guid.NewGuid(), userId, model.Name.Trim(), model.CurrencyCode.ToUpperInvariant(), model.StartDate, model.Days, model.Adults, model.Children, model.Infants, model.Women, model.Men, model.Budget, timeProvider.GetUtcNow());
        foreach (var destination in model.Destinations.OrderBy(item => item.Order))
            trip.Destinations.Add(new TripDestination(Guid.NewGuid(), trip.Id, destination.Order, destination.CountryCode.ToUpperInvariant(), destination.CityName.Trim()));
        database.Trips.Add(trip);
        await database.SaveChangesAsync(cancellationToken);
        return ToReadModel(trip);
    }

    public async Task<IReadOnlyList<TripReadModel>> GetForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var trips = await database.Trips.AsNoTracking().Include(trip => trip.Destinations)
            .Where(trip => trip.UserId == userId).OrderByDescending(trip => trip.CreatedAtUtc).ToListAsync(cancellationToken);
        return trips.Select(ToReadModel).ToList();
    }

    public async Task<TripReadModel?> GetByIdAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
    {
        var trip = await database.Trips.AsNoTracking()
            .Include(item => item.Destinations)
            .SingleOrDefaultAsync(item => item.Id == tripId && item.UserId == userId, cancellationToken);

        return trip is null ? null : ToReadModel(trip);
    }

    public async Task<bool> DeleteAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
    {
        var trip = await database.Trips.SingleOrDefaultAsync(item => item.Id == tripId && item.UserId == userId, cancellationToken);
        if (trip is null) return false;
        database.Trips.Remove(trip);
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static TripReadModel ToReadModel(Trip trip) => new(trip.Id, trip.Name, trip.CurrencyCode, trip.StartDate, trip.Days, trip.Adults, trip.Children, trip.Infants, trip.Women, trip.Men, trip.Budget,
        trip.Destinations.OrderBy(item => item.Order).Select(item => new TripDestinationReadModel(item.Id, item.CountryCode, item.CityName, item.Order)).ToArray(), trip.CreatedAtUtc, trip.UpdatedAtUtc);
}
