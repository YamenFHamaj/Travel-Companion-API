namespace TravelCompanion.Domain.Places;

/// <summary>What kind of visit a place is; the planner uses it for pacing and interest matching.</summary>
public enum PlaceCategory
{
    Landmark,
    Square,
    Museum,
    Historic,
    Religious,
    Park,
    Nature,
    Family,
    Shopping,
    Entertainment
}

/// <summary>A notable place imported from an open data source and kept so later plans do not refetch it.</summary>
public sealed class Place
{
    private Place() { }

    public Place(Guid id, string externalId, string source, string englishName, string? arabicName, decimal latitude, decimal longitude, PlaceCategory category, int popularity, DateTimeOffset fetchedAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalId);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        Id = id;
        ExternalId = externalId.Trim();
        Source = source.Trim();
        Update(englishName, arabicName, latitude, longitude, category, popularity, fetchedAtUtc);
    }

    public Guid Id { get; private set; }

    /// <summary>The source's stable identifier, for example a Wikidata item id such as Q1865249.</summary>
    public string ExternalId { get; private set; } = string.Empty;
    public string Source { get; private set; } = string.Empty;
    public string EnglishName { get; private set; } = string.Empty;
    public string? ArabicName { get; private set; }
    public decimal Latitude { get; private set; }
    public decimal Longitude { get; private set; }
    public PlaceCategory Category { get; private set; }

    /// <summary>How widely the place is documented (Wikipedia language editions); a proxy for how much travellers care about it.</summary>
    public int Popularity { get; private set; }
    public DateTimeOffset FetchedAtUtc { get; private set; }

    /// <summary>The matching Google Maps place, when one was found near the coordinates. Google allows place IDs to be stored.</summary>
    public string? GooglePlaceId { get; private set; }

    /// <summary>When the place was last looked up on Google; null means never checked.</summary>
    public DateTimeOffset? GoogleCheckedAtUtc { get; private set; }

    public bool NeedsGoogleCheck(DateTimeOffset now, TimeSpan maxAge) => GoogleCheckedAtUtc is null || now - GoogleCheckedAtUtc.Value >= maxAge;

    public void MarkGoogleChecked(string? googlePlaceId, DateTimeOffset checkedAtUtc)
    {
        GooglePlaceId = string.IsNullOrWhiteSpace(googlePlaceId) ? null : googlePlaceId.Trim();
        GoogleCheckedAtUtc = checkedAtUtc;
    }

    public void Update(string englishName, string? arabicName, decimal latitude, decimal longitude, PlaceCategory category, int popularity, DateTimeOffset fetchedAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(englishName);
        ArgumentOutOfRangeException.ThrowIfLessThan(latitude, -90m);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(latitude, 90m);
        ArgumentOutOfRangeException.ThrowIfLessThan(longitude, -180m);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(longitude, 180m);
        ArgumentOutOfRangeException.ThrowIfNegative(popularity);
        EnglishName = englishName.Trim();
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
        Latitude = latitude;
        Longitude = longitude;
        Category = category;
        Popularity = popularity;
        FetchedAtUtc = fetchedAtUtc;
    }
}

/// <summary>Records that the surroundings of a city were imported, so the next request reads the database instead of the source.</summary>
public sealed class PlaceArea
{
    private PlaceArea() { }

    public PlaceArea(Guid id, Guid cityId, decimal radiusKm, int placeCount, DateTimeOffset fetchedAtUtc)
    {
        Id = id;
        CityId = cityId;
        MarkFetched(radiusKm, placeCount, fetchedAtUtc);
    }

    public Guid Id { get; private set; }
    public Guid CityId { get; private set; }
    public decimal RadiusKm { get; private set; }
    public int PlaceCount { get; private set; }
    public DateTimeOffset FetchedAtUtc { get; private set; }

    public void MarkFetched(decimal radiusKm, int placeCount, DateTimeOffset fetchedAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(radiusKm);
        ArgumentOutOfRangeException.ThrowIfNegative(placeCount);
        RadiusKm = radiusKm;
        PlaceCount = placeCount;
        FetchedAtUtc = fetchedAtUtc;
    }

    public bool IsFresh(DateTimeOffset now, TimeSpan maxAge) => now - FetchedAtUtc < maxAge;
}
