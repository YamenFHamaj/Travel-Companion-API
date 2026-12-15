namespace TravelCompanion.Domain.Trips;

public sealed class Trip
{
    private Trip() { }

    public Trip(Guid id, Guid userId, string name, string currencyCode, DateOnly startDate, int days, int adults, int children, int infants, int women, int men, decimal budget, DateTimeOffset now)
    {
        Id = id; UserId = userId; Name = name; CurrencyCode = currencyCode; StartDate = startDate; Days = days;
        Adults = adults; Children = children; Infants = infants; Women = women; Men = men; Budget = budget;
        CreatedAtUtc = now; UpdatedAtUtc = now;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string CurrencyCode { get; private set; } = "USD";
    public DateOnly StartDate { get; private set; }
    public int Days { get; private set; }
    public int Adults { get; private set; }
    public int Children { get; private set; }
    public int Infants { get; private set; }
    public int Women { get; private set; }
    public int Men { get; private set; }
    public decimal Budget { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public ICollection<TripDestination> Destinations { get; } = new List<TripDestination>();

    /// <summary>Incremented on every itinerary replacement; clients send it back to detect edits made on another device.</summary>
    public int ItineraryVersion { get; private set; }
    public ICollection<TripStop> Stops { get; } = new List<TripStop>();

    public void UpdateDetails(string name, string currencyCode, DateOnly startDate, int days, int adults, int children, int infants, int women, int men, decimal budget,
        IEnumerable<TripDestination> destinations, DateTimeOffset now)
    {
        Name = name; CurrencyCode = currencyCode; StartDate = startDate; Days = days;
        Adults = adults; Children = children; Infants = infants; Women = women; Men = men; Budget = budget;
        Destinations.Clear();
        foreach (var destination in destinations) Destinations.Add(destination);
        UpdatedAtUtc = now;
    }

    /// <summary>Replaces the whole itinerary. Undo/redo and replanning on the client rewrite all days at once, so stops are not edited individually.</summary>
    public void ReplaceItinerary(IEnumerable<TripStop> stops, DateTimeOffset now)
    {
        var ordered = stops.ToList();
        if (ordered.Any(stop => stop.TripId != Id)) throw new ArgumentException("Every stop must belong to this trip.", nameof(stops));
        if (ordered.GroupBy(stop => (stop.DayIndex, stop.Position)).Any(group => group.Count() > 1))
            throw new ArgumentException("Each day position can only hold one stop.", nameof(stops));
        Stops.Clear();
        foreach (var stop in ordered) Stops.Add(stop);
        ItineraryVersion++;
        UpdatedAtUtc = now;
    }
}

public sealed class TripDestination
{
    private TripDestination() { }
    public TripDestination(Guid id, Guid tripId, int order, string countryCode, string cityName)
    { Id = id; TripId = tripId; Order = order; CountryCode = countryCode; CityName = cityName; }

    public Guid Id { get; private set; }
    public Guid TripId { get; private set; }
    public int Order { get; private set; }
    public string CountryCode { get; private set; } = string.Empty;
    public string CityName { get; private set; } = string.Empty;
}

public sealed class TripStop
{
    private TripStop() { }

    public TripStop(Guid id, Guid tripId, int dayIndex, int position, string name, string? time, string? detail, string? description, string? durationText, string? icon,
        decimal? cost, decimal? latitude, decimal? longitude, string? mapQuery, string? travelFromPrevious, bool isOvernight, bool isLocked, string extras)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dayIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A stop needs a name.", nameof(name));
        if (cost < 0) throw new ArgumentOutOfRangeException(nameof(cost));
        if (latitude is < -90 or > 90) throw new ArgumentOutOfRangeException(nameof(latitude));
        if (longitude is < -180 or > 180) throw new ArgumentOutOfRangeException(nameof(longitude));
        Id = id; TripId = tripId; DayIndex = dayIndex; Position = position; Name = name.Trim(); Time = time; Detail = detail; Description = description;
        DurationText = durationText; Icon = icon; Cost = cost; Latitude = latitude; Longitude = longitude; MapQuery = mapQuery;
        TravelFromPrevious = travelFromPrevious; IsOvernight = isOvernight; IsLocked = isLocked; Extras = string.IsNullOrWhiteSpace(extras) ? "{}" : extras;
    }

    public Guid Id { get; private set; }
    public Guid TripId { get; private set; }
    public int DayIndex { get; private set; }
    public int Position { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Time { get; private set; }
    public string? Detail { get; private set; }
    public string? Description { get; private set; }
    public string? DurationText { get; private set; }
    public string? Icon { get; private set; }
    public decimal? Cost { get; private set; }
    public decimal? Latitude { get; private set; }
    public decimal? Longitude { get; private set; }
    public string? MapQuery { get; private set; }
    public string? TravelFromPrevious { get; private set; }
    public bool IsOvernight { get; private set; }
    public bool IsLocked { get; private set; }
    /// <summary>JSON object with stop fields the API does not model (e.g. foodGuide, photo), returned unchanged.</summary>
    public string Extras { get; private set; } = "{}";
}
