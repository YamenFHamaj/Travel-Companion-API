namespace TravelCompanion.Application.ReferenceData;

public sealed record CountryModel(string Code, string Name, string CurrencyCode);
public sealed record CityModel(string Id, string CountryCode, string Name);
public sealed record CurrencyRateModel(string Code, string Name, string Symbol, decimal? UnitsPerUsd, DateTimeOffset? UpdatedAtUtc, string Source);
public sealed record CountryTravelGuideModel(string CountryCode, string CountryName, string CurrencyCode, IReadOnlyList<string> Languages, IReadOnlyList<string> PaymentMethods, IReadOnlyList<string> TransportModes, string Culture, string VisaStatus, string VisaNote, DateTimeOffset UpdatedAtUtc, string Source,
    IReadOnlyList<string> LanguageCodes, string? CallingCode, string? FactsSource, DateTimeOffset? FactsUpdatedAtUtc);

public interface IReferenceDataService
{
    Task<IReadOnlyList<CountryModel>> GetCountriesAsync(string language, CancellationToken cancellationToken);
    Task<IReadOnlyList<CityModel>> GetCitiesAsync(string countryCode, string language, CancellationToken cancellationToken);
    Task<IReadOnlyList<CurrencyRateModel>> GetCurrenciesAsync(string language, CancellationToken cancellationToken);
    Task<IReadOnlyList<CountryTravelGuideModel>> GetTravelGuidesAsync(IReadOnlyCollection<string> countryCodes, string nationalityCode, string language, CancellationToken cancellationToken);
}

/// <summary>A section of official travel advice, as plain paragraphs.</summary>
public sealed record TravelAdvisorySectionModel(string Slug, string Title, string Text);

/// <param name="Level">none, parts-essential, parts, whole-essential or whole: the strongest FCDO advice against travel.</param>
public sealed record TravelAdvisoryModel(string CountryCode, string Level, IReadOnlyList<string> AlertStatuses, IReadOnlyList<TravelAdvisorySectionModel> Sections,
    string SourceUrl, string Source, string Licence, DateTimeOffset? PublishedAtUtc, DateTimeOffset FetchedAtUtc);

public interface ITravelAdvisoryService
{
    /// <summary>The stored advice, refreshed from FCDO when older than 12 hours; null when FCDO has no page for the country.</summary>
    Task<TravelAdvisoryModel?> GetAsync(string countryCode, CancellationToken cancellationToken);
}
