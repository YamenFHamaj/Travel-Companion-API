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
