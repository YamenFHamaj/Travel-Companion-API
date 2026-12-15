using System.Text.Json;
using TravelCompanion.Api.Trips;
using TravelCompanion.Application.Trips;
using TravelCompanion.Domain.Trips;

namespace TravelCompanion.UnitTests;

public sealed class TripItineraryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 8, 0, 0, TimeSpan.Zero);

    private static Trip NewTrip() => new(Guid.NewGuid(), Guid.NewGuid(), "Armenia", "USD", new DateOnly(2027, 1, 1), 3, 2, 0, 0, 1, 1, 1000m, Now);

    private static TripStop Stop(Trip trip, int day, int position, string name = "Garni") =>
        new(Guid.NewGuid(), trip.Id, day, position, name, "09:00", null, null, null, null, 10m, 40.1m, 44.7m, null, null, false, false, "{}");

    [Fact]
    public void ReplaceItineraryReplacesStopsAndBumpsVersion()
    {
        var trip = NewTrip();
        trip.ReplaceItinerary([Stop(trip, 0, 0), Stop(trip, 0, 1, "Geghard")], Now);
        Assert.Equal(1, trip.ItineraryVersion);

        trip.ReplaceItinerary([Stop(trip, 1, 0, "Sevan")], Now.AddMinutes(1));
        Assert.Equal(2, trip.ItineraryVersion);
        Assert.Equal("Sevan", Assert.Single(trip.Stops).Name);
        Assert.Equal(Now.AddMinutes(1), trip.UpdatedAtUtc);
    }

    [Fact]
    public void ReplaceItineraryRejectsDuplicatePositionsAndForeignStops()
    {
        var trip = NewTrip();
        Assert.Throws<ArgumentException>(() => trip.ReplaceItinerary([Stop(trip, 0, 0), Stop(trip, 0, 0)], Now));
        Assert.Throws<ArgumentException>(() => trip.ReplaceItinerary([Stop(NewTrip(), 0, 0)], Now));
        Assert.Equal(0, trip.ItineraryVersion);
    }

    [Fact]
    public void StopRejectsInvalidCoordinatesAndCost()
    {
        var trip = NewTrip();
        Assert.Throws<ArgumentOutOfRangeException>(() => new TripStop(Guid.NewGuid(), trip.Id, 0, 0, "x", null, null, null, null, null, -1m, null, null, null, null, false, false, "{}"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TripStop(Guid.NewGuid(), trip.Id, 0, 0, "x", null, null, null, null, null, null, 91m, null, null, null, false, false, "{}"));
        Assert.Throws<ArgumentException>(() => new TripStop(Guid.NewGuid(), trip.Id, 0, 0, " ", null, null, null, null, null, null, null, null, null, null, false, false, "{}"));
    }

    private static TripStopModel StopModel(string name = "Garni", string? time = "09:00", JsonElement? extras = null) =>
        new(name, time, null, null, null, null, null, null, null, null, null, false, false, extras);

    [Fact]
    public void ValidatorAcceptsAValidItinerary()
    {
        using var extras = JsonDocument.Parse("""{"foodGuide":"Try lavash"}""");
        var model = new TripItineraryWriteModel(0, [new TripItineraryDayModel(0, [StopModel(extras: extras.RootElement.Clone())]), new TripItineraryDayModel(1, [])]);
        Assert.True(new TripItineraryWriteModelValidator().Validate(model).IsValid);
    }

    [Theory]
    [InlineData("25:00")]
    [InlineData("9am")]
    public void ValidatorRejectsInvalidTime(string time)
    {
        var model = new TripItineraryWriteModel(0, [new TripItineraryDayModel(0, [StopModel(time: time)])]);
        Assert.False(new TripItineraryWriteModelValidator().Validate(model).IsValid);
    }

    [Fact]
    public void ValidatorRejectsDuplicateDaysTooManyStopsAndNonObjectExtras()
    {
        var validator = new TripItineraryWriteModelValidator();
        Assert.False(validator.Validate(new TripItineraryWriteModel(0, [new TripItineraryDayModel(0, []), new TripItineraryDayModel(0, [])])).IsValid);
        Assert.False(validator.Validate(new TripItineraryWriteModel(0, [new TripItineraryDayModel(0, Enumerable.Range(0, 51).Select(i => StopModel($"Stop {i}")).ToArray())])).IsValid);
        using var array = JsonDocument.Parse("[1,2]");
        Assert.False(validator.Validate(new TripItineraryWriteModel(0, [new TripItineraryDayModel(0, [StopModel(extras: array.RootElement.Clone())])])).IsValid);
        Assert.False(validator.Validate(new TripItineraryWriteModel(-1, [])).IsValid);
    }
}
