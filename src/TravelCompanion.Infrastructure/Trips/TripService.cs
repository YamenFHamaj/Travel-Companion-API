using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TravelCompanion.Application.Trips;
using TravelCompanion.Domain.Trips;
using TravelCompanion.Infrastructure.Persistence;
using TravelCompanion.Application.Analytics;
using TravelCompanion.Domain.Analytics;

namespace TravelCompanion.Infrastructure.Trips;

public sealed class TripService(AppDbContext database, TimeProvider timeProvider, IActivityTracker activityTracker) : ITripService
{
    public async Task<TripReadModel> CreateAsync(Guid userId, TripWriteModel model, CancellationToken cancellationToken)
    {
        var trip = new Trip(Guid.NewGuid(), userId, model.Name.Trim(), model.CurrencyCode.ToUpperInvariant(), model.StartDate, model.Days, model.Adults, model.Children, model.Infants, model.Women, model.Men, model.Budget, timeProvider.GetUtcNow());
        foreach (var destination in model.Destinations.OrderBy(item => item.Order))
            trip.Destinations.Add(new TripDestination(Guid.NewGuid(), trip.Id, destination.Order, destination.CountryCode.ToUpperInvariant(), destination.CityName.Trim()));
        database.Trips.Add(trip);
        await database.SaveChangesAsync(cancellationToken);
        await activityTracker.TrackAsync(userId, ActivityEventTypes.TripCreated, "Trip", trip.Id.ToString(), new { destinationCount = trip.Destinations.Count, trip.Days }, cancellationToken);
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

    public async Task<TripReadModel?> UpdateAsync(Guid userId, Guid tripId, TripWriteModel model, CancellationToken cancellationToken)
    {
        var trip = await database.Trips.Include(item => item.Destinations)
            .SingleOrDefaultAsync(item => item.Id == tripId && item.UserId == userId, cancellationToken);
        if (trip is null) return null;
        var budgetChanged = trip.Budget != model.Budget;
        var destinations = model.Destinations.OrderBy(item => item.Order)
            .Select(item => new TripDestination(Guid.NewGuid(), trip.Id, item.Order, item.CountryCode.ToUpperInvariant(), item.CityName.Trim())).ToList();
        trip.UpdateDetails(model.Name.Trim(), model.CurrencyCode.ToUpperInvariant(), model.StartDate, model.Days, model.Adults, model.Children, model.Infants,
            model.Women, model.Men, model.Budget, destinations, timeProvider.GetUtcNow());
        await database.SaveChangesAsync(cancellationToken);
        await activityTracker.TrackAsync(userId, ActivityEventTypes.TripUpdated, "Trip", trip.Id.ToString(), new { destinationCount = destinations.Count, trip.Days }, cancellationToken);
        if (budgetChanged)
            await activityTracker.TrackAsync(userId, ActivityEventTypes.BudgetUpdated, "Trip", trip.Id.ToString(), null, cancellationToken);
        return ToReadModel(trip);
    }

    public async Task<TripItineraryModel?> GetItineraryAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
    {
        var trip = await database.Trips.AsNoTracking().Include(item => item.Stops)
            .SingleOrDefaultAsync(item => item.Id == tripId && item.UserId == userId, cancellationToken);
        return trip is null ? null : ToItineraryModel(trip);
    }

    public async Task<TripItineraryUpdateResult> ReplaceItineraryAsync(Guid userId, Guid tripId, TripItineraryWriteModel model, CancellationToken cancellationToken)
    {
        var trip = await database.Trips.Include(item => item.Stops)
            .SingleOrDefaultAsync(item => item.Id == tripId && item.UserId == userId, cancellationToken);
        if (trip is null) return new(TripItineraryUpdateStatus.NotFound, 0);
        if (trip.ItineraryVersion != model.ExpectedVersion) return new(TripItineraryUpdateStatus.VersionConflict, trip.ItineraryVersion);
        if (model.Days.Any(day => day.DayIndex >= trip.Days)) return new(TripItineraryUpdateStatus.DayOutOfRange, trip.ItineraryVersion);

        var previousStopCount = trip.Stops.Count;

        var stops = model.Days.SelectMany(day => day.Stops.Select((stop, position) => new TripStop(Guid.NewGuid(), trip.Id, day.DayIndex, position, stop.Name,
            Blank(stop.Time), Blank(stop.Detail), Blank(stop.Description), Blank(stop.DurationText), Blank(stop.Icon), stop.Cost, stop.Latitude, stop.Longitude,
            Blank(stop.MapQuery), Blank(stop.TravelFromPrevious), stop.IsOvernight, stop.IsLocked,
            stop.Extras is { ValueKind: JsonValueKind.Object } extras ? extras.GetRawText() : "{}")));
        trip.ReplaceItinerary(stops, timeProvider.GetUtcNow());
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request replaced the itinerary between our read and write.
            var current = await database.Trips.AsNoTracking().Where(item => item.Id == tripId).Select(item => item.ItineraryVersion).SingleAsync(cancellationToken);
            return new(TripItineraryUpdateStatus.VersionConflict, current);
        }
        var newStopCount = trip.Stops.Count;
        await activityTracker.TrackAsync(userId, ActivityEventTypes.ItineraryGenerated, "Trip", trip.Id.ToString(), new { stopCount = newStopCount, dayCount = model.Days.Count }, cancellationToken);
        if (newStopCount > previousStopCount)
            await activityTracker.TrackAsync(userId, ActivityEventTypes.ItineraryStopAdded, "Trip", trip.Id.ToString(), new { count = newStopCount - previousStopCount }, cancellationToken);
        else if (newStopCount < previousStopCount)
            await activityTracker.TrackAsync(userId, ActivityEventTypes.ItineraryStopRemoved, "Trip", trip.Id.ToString(), new { count = previousStopCount - newStopCount }, cancellationToken);
        return new(TripItineraryUpdateStatus.Updated, trip.ItineraryVersion, ToItineraryModel(trip));
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static TripItineraryModel ToItineraryModel(Trip trip) => new(trip.ItineraryVersion, trip.Stops
        .GroupBy(stop => stop.DayIndex).OrderBy(group => group.Key)
        .Select(group => new TripItineraryDayModel(group.Key, group.OrderBy(stop => stop.Position).Select(ToStopModel).ToArray())).ToArray());

    private static TripStopModel ToStopModel(TripStop stop)
    {
        JsonElement? extras = null;
        if (stop.Extras != "{}")
        {
            using var document = JsonDocument.Parse(stop.Extras);
            extras = document.RootElement.Clone();
        }
        return new(stop.Name, stop.Time, stop.Detail, stop.Description, stop.DurationText, stop.Icon, stop.Cost, stop.Latitude, stop.Longitude,
            stop.MapQuery, stop.TravelFromPrevious, stop.IsOvernight, stop.IsLocked, extras);
    }

    private static TripReadModel ToReadModel(Trip trip) => new(trip.Id, trip.Name, trip.CurrencyCode, trip.StartDate, trip.Days, trip.Adults, trip.Children, trip.Infants, trip.Women, trip.Men, trip.Budget,
        trip.Destinations.OrderBy(item => item.Order).Select(item => new TripDestinationReadModel(item.Id, item.CountryCode, item.CityName, item.Order)).ToArray(), trip.CreatedAtUtc, trip.UpdatedAtUtc);
}
