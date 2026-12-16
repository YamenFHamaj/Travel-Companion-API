namespace TravelCompanion.Domain.ReferenceData;

public sealed class Country
{
    private Country() { }
    public Country(string code, string englishName, string arabicName, string currencyCode)
    { Code = code; EnglishName = englishName; ArabicName = arabicName; CurrencyCode = currencyCode; }
    public string Code { get; private set; } = string.Empty;
    public string EnglishName { get; private set; } = string.Empty;
    public string ArabicName { get; private set; } = string.Empty;
    public string CurrencyCode { get; private set; } = "USD";
    /// <summary>Price level relative to the United States (1.0): PPP conversion factor for private consumption over the market exchange rate.</summary>
    public decimal? PriceLevel { get; private set; }
    public int? PriceLevelYear { get; private set; }

    public void SetPriceLevel(decimal priceLevel, int year)
    {
        if (priceLevel is <= 0 or > 10) return;
        PriceLevel = Math.Round(priceLevel, 4);
        PriceLevelYear = year;
    }
}

/// <summary>
/// Official travel advice for one country from the UK Foreign, Commonwealth &amp; Development Office (Open Government Licence v3.0),
/// stored so the app reads it from the database and refreshes it at most twice a day.
/// </summary>
public sealed class TravelAdvisory
{
    private TravelAdvisory() { }
    public TravelAdvisory(string countryCode, string sourceSlug, DateTimeOffset fetchedAtUtc)
    {
        CountryCode = countryCode;
        SourceSlug = sourceSlug;
        FetchedAtUtc = fetchedAtUtc;
    }
    public string CountryCode { get; private set; } = string.Empty;
    /// <summary>gov.uk path segment, such as "syria".</summary>
    public string SourceSlug { get; private set; } = string.Empty;
    /// <summary>JSON array of FCDO alert statuses, such as ["avoid_all_travel_to_parts"]; empty when no travel is advised against.</summary>
    public string AlertStatuses { get; private set; } = "[]";
    /// <summary>JSON array of {slug, title, text} sections, text as plain paragraphs.</summary>
    public string Sections { get; private set; } = "[]";
    public DateTimeOffset? PublishedAtUtc { get; private set; }
    public DateTimeOffset FetchedAtUtc { get; private set; }

    public void Update(string alertStatusesJson, string sectionsJson, DateTimeOffset? publishedAtUtc, DateTimeOffset fetchedAtUtc)
    {
        AlertStatuses = alertStatusesJson;
        Sections = sectionsJson;
        PublishedAtUtc = publishedAtUtc;
        FetchedAtUtc = fetchedAtUtc;
    }

    public bool IsFresh(DateTimeOffset now, TimeSpan maxAge) => now - FetchedAtUtc < maxAge;
}

public static class CityNameSources
{
    public const string Curated = "curated";
    public const string Wikidata = "wikidata";
    public const string GeoNames = "geonames";
    public const string None = "none";
}

public sealed class City
{
    private City() { }
    public City(Guid id, string countryCode, string englishName, string arabicName, decimal? latitude = null, decimal? longitude = null)
    {
        Id = id;
        CountryCode = countryCode;
        EnglishName = englishName;
        ArabicName = arabicName;
        ArabicNameSource = string.Equals(arabicName, englishName, StringComparison.Ordinal) ? CityNameSources.None : CityNameSources.Curated;
        UpdateCoordinates(latitude, longitude);
    }
    public Guid Id { get; private set; }
    public string CountryCode { get; private set; } = string.Empty;
    public string EnglishName { get; private set; } = string.Empty;
    public string ArabicName { get; private set; } = string.Empty;
    public decimal? Latitude { get; private set; }
    public decimal? Longitude { get; private set; }
    /// <summary>GeoNames id, set once the city is matched to the GeoNames catalog.</summary>
    public int? GeoNameId { get; private set; }
    public int? Population { get; private set; }
    /// <summary>Where <see cref="ArabicName"/> came from: curated (seed or edit, never overwritten), wikidata, geonames, or none (English copy).</summary>
    public string ArabicNameSource { get; private set; } = CityNameSources.None;

    public bool HasCuratedArabicName => ArabicNameSource == CityNameSources.Curated;

    /// <summary>Applies a GeoNames record. The English name changes only from a diacritic spelling to its ASCII form.</summary>
    public void ApplyGeoNames(int geoNameId, string englishName, decimal? latitude, decimal? longitude, int population)
    {
        GeoNameId = geoNameId;
        Population = population >= 0 ? population : null;
        if (!string.IsNullOrWhiteSpace(englishName) && !string.Equals(EnglishName, englishName, StringComparison.Ordinal) && ArabicName == EnglishName)
            ArabicName = englishName.Trim();
        if (!string.IsNullOrWhiteSpace(englishName)) EnglishName = englishName.Trim();
        UpdateCoordinates(latitude, longitude);
    }

    /// <summary>Sets an Arabic name from an open source unless an editor or the seed curated one.</summary>
    public void SetArabicName(string arabicName, string source)
    {
        if (HasCuratedArabicName || string.IsNullOrWhiteSpace(arabicName)) return;
        ArabicName = arabicName.Trim();
        ArabicNameSource = source;
    }

    public void MarkArabicNameCurated(string arabicName)
    {
        if (string.IsNullOrWhiteSpace(arabicName)) return;
        ArabicName = arabicName.Trim();
        ArabicNameSource = CityNameSources.Curated;
    }

    public void UpdateCoordinates(decimal? latitude, decimal? longitude)
    {
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            Latitude = null;
            Longitude = null;
            return;
        }

        Latitude = latitude;
        Longitude = longitude;
    }
}

public sealed class Currency
{
    private Currency() { }
    public Currency(string code, string englishName, string arabicName, string symbol)
    { Code = code; EnglishName = englishName; ArabicName = arabicName; Symbol = symbol; }
    public string Code { get; private set; } = string.Empty;
    public string EnglishName { get; private set; } = string.Empty;
    public string ArabicName { get; private set; } = string.Empty;
    public string Symbol { get; private set; } = string.Empty;
}

public sealed class ExchangeRate
{
    private ExchangeRate() { }
    public ExchangeRate(string quoteCurrency, decimal unitsPerUsd, DateTimeOffset updatedAtUtc, string source)
    { QuoteCurrency = quoteCurrency; UnitsPerUsd = unitsPerUsd; UpdatedAtUtc = updatedAtUtc; Source = source; }
    public string BaseCurrency { get; private set; } = "USD";
    public string QuoteCurrency { get; private set; } = string.Empty;
    public decimal UnitsPerUsd { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public string Source { get; private set; } = "seed";
    public void Update(decimal unitsPerUsd, DateTimeOffset updatedAtUtc, string source)
    { UnitsPerUsd = unitsPerUsd; UpdatedAtUtc = updatedAtUtc; Source = source; }
}

public sealed class CountryTravelGuide
{
    private CountryTravelGuide() { }
    public CountryTravelGuide(string countryCode, string languages, string paymentMethods, string transportModes, string cultureAr, string cultureEn, DateTimeOffset updatedAtUtc, string source)
    { CountryCode = countryCode; Languages = languages; PaymentMethods = paymentMethods; TransportModes = transportModes; CultureAr = cultureAr; CultureEn = cultureEn; UpdatedAtUtc = updatedAtUtc; Source = source; }
    public string CountryCode { get; private set; } = string.Empty;
    public string Languages { get; private set; } = "[]";
    public string PaymentMethods { get; private set; } = "[]";
    public string TransportModes { get; private set; } = "[]";
    public string CultureAr { get; private set; } = string.Empty;
    public string CultureEn { get; private set; } = string.Empty;
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public string Source { get; private set; } = "seed";

    /// <summary>ISO 639 language codes for the official languages, as a JSON array; empty until country facts are imported.</summary>
    public string LanguageCodes { get; private set; } = "[]";
    public string? CallingCode { get; private set; }
    /// <summary>Provider of the imported country facts (languages, calling code). The other guide fields keep <see cref="Source"/>.</summary>
    public string? FactsSource { get; private set; }
    public DateTimeOffset? FactsUpdatedAtUtc { get; private set; }

    public void UpdateCountryFacts(string languages, string languageCodes, string? callingCode, string factsSource, DateTimeOffset now)
    { Languages = languages; LanguageCodes = languageCodes; CallingCode = callingCode; FactsSource = factsSource; FactsUpdatedAtUtc = now; }
}

public sealed class VisaRequirement
{
    private VisaRequirement() { }
    public VisaRequirement(string nationalityCode, string destinationCode, string status, string notesAr, string notesEn, DateTimeOffset updatedAtUtc, string source,
        string? sourceUrl = null, DateTimeOffset? lastVerifiedAtUtc = null, string confidenceLevel = "Unknown", string verificationStatus = "Unknown")
    {
        NationalityCode = nationalityCode; DestinationCode = destinationCode; Status = status; NotesAr = notesAr; NotesEn = notesEn;
        UpdatedAtUtc = updatedAtUtc; Source = source; SourceUrl = sourceUrl; LastVerifiedAtUtc = lastVerifiedAtUtc;
        ConfidenceLevel = confidenceLevel; VerificationStatus = verificationStatus;
    }
    public string NationalityCode { get; private set; } = string.Empty;
    public string DestinationCode { get; private set; } = string.Empty;
    public string Status { get; private set; } = "unknown";
    public string NotesAr { get; private set; } = string.Empty;
    public string NotesEn { get; private set; } = string.Empty;
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public string Source { get; private set; } = "seed";
    public string? SourceUrl { get; private set; }
    public DateTimeOffset? LastVerifiedAtUtc { get; private set; }
    public string ConfidenceLevel { get; private set; } = "Unknown";
    public string VerificationStatus { get; private set; } = "Unknown";

    public void Update(string status, string notesAr, string notesEn, DateTimeOffset updatedAtUtc, string source, string? sourceUrl,
        DateTimeOffset? lastVerifiedAtUtc, string confidenceLevel, string verificationStatus)
    {
        Status = status; NotesAr = notesAr; NotesEn = notesEn; UpdatedAtUtc = updatedAtUtc; Source = source;
        SourceUrl = sourceUrl; LastVerifiedAtUtc = lastVerifiedAtUtc; ConfidenceLevel = confidenceLevel; VerificationStatus = verificationStatus;
    }
}
