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
