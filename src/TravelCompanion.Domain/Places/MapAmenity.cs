namespace TravelCompanion.Domain.Places;

/// <summary>What a traveller looks for around a stop.</summary>
public enum NearbyServiceKind
{
    Food,
    Medical,
    Exchange,
    Kids,
    Hotels
}

/// <summary>A restaurant, pharmacy, exchange office, playground or similar from OpenStreetMap (ODbL), kept so later look-ups do not refetch it.</summary>
public sealed class MapAmenity
{
    private MapAmenity() { }

    public MapAmenity(Guid id, string osmKey, NearbyServiceKind kind, string subtype, decimal latitude, decimal longitude, DateTimeOffset fetchedAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(osmKey);
        Id = id;
        OsmKey = osmKey.Trim();
        Update(kind, subtype, null, null, null, latitude, longitude, null, null, null, null, fetchedAtUtc);
    }

    public Guid Id { get; private set; }

    /// <summary>The OpenStreetMap element, such as "node/123".</summary>
    public string OsmKey { get; private set; } = string.Empty;
    public NearbyServiceKind Kind { get; private set; }

    /// <summary>The OpenStreetMap tag value, such as restaurant, pharmacy or playground.</summary>
    public string Subtype { get; private set; } = string.Empty;
    public string? Name { get; private set; }
    public string? ArabicName { get; private set; }
    public string? EnglishName { get; private set; }
    public decimal Latitude { get; private set; }
    public decimal Longitude { get; private set; }
    public string? Cuisine { get; private set; }
    public string? OpeningHours { get; private set; }
    public string? Phone { get; private set; }
    public string? Website { get; private set; }
    /// <summary>Official star rating (OpenStreetMap "stars"), 1 to 7; hotels only.</summary>
    public int? Stars { get; private set; }
    /// <summary>Whether entry costs money (OpenStreetMap "fee"); null when the map does not say.</summary>
    public bool? Fee { get; private set; }
    public DateTimeOffset FetchedAtUtc { get; private set; }

    public void SetDetails(int? stars, bool? fee)
    {
        Stars = stars is >= 1 and <= 7 ? stars : null;
        Fee = fee;
    }

    public void Update(NearbyServiceKind kind, string subtype, string? name, string? arabicName, string? englishName, decimal latitude, decimal longitude, string? cuisine, string? openingHours, string? phone, string? website, DateTimeOffset fetchedAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subtype);
        ArgumentOutOfRangeException.ThrowIfLessThan(latitude, -90m);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(latitude, 90m);
        ArgumentOutOfRangeException.ThrowIfLessThan(longitude, -180m);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(longitude, 180m);
        Kind = kind;
        Subtype = subtype.Trim();
        Name = Clean(name);
        ArabicName = Clean(arabicName);
        EnglishName = Clean(englishName);
        Latitude = latitude;
        Longitude = longitude;
        Cuisine = Clean(cuisine);
        OpeningHours = Clean(openingHours);
        Phone = Clean(phone);
        Website = Clean(website);
        FetchedAtUtc = fetchedAtUtc;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>Records that the amenities in one map tile were imported, so the next look-up reads the database.</summary>
public sealed class MapAmenityTile
{
    private MapAmenityTile() { }

    public MapAmenityTile(Guid id, string key, int amenityCount, DateTimeOffset fetchedAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        Id = id;
        Key = key;
        MarkFetched(amenityCount, fetchedAtUtc);
    }

    public Guid Id { get; private set; }

    /// <summary>Tile row and column, such as "1694:1775", on a grid of <see cref="SizeDegrees"/>.</summary>
    public string Key { get; private set; } = string.Empty;
    public int AmenityCount { get; private set; }
    public DateTimeOffset FetchedAtUtc { get; private set; }

    /// <summary>About 2 km; small enough that one Overpass query stays quick even in dense city centres.</summary>
    public const decimal SizeDegrees = 0.02m;

    public void MarkFetched(int amenityCount, DateTimeOffset fetchedAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amenityCount);
        AmenityCount = amenityCount;
        FetchedAtUtc = fetchedAtUtc;
    }

    public bool IsFresh(DateTimeOffset now, TimeSpan maxAge) => now - FetchedAtUtc < maxAge;
}
