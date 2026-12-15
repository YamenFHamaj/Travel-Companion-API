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
        UpdateCoordinates(latitude, longitude);
    }
    public Guid Id { get; private set; }
    public string CountryCode { get; private set; } = string.Empty;
    public string EnglishName { get; private set; } = string.Empty;
    public string ArabicName { get; private set; } = string.Empty;
    public decimal? Latitude { get; private set; }
    public decimal? Longitude { get; private set; }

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
