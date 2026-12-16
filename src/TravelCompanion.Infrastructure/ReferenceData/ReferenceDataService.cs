using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using System.Globalization;
using System.Text.Json;
using TravelCompanion.Application.ReferenceData;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.ReferenceData;

public sealed class ReferenceDataService(AppDbContext database, IDistributedCache cache) : IReferenceDataService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly DistributedCacheEntryOptions CacheOptions = new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(12) };
    private static readonly Dictionary<string, string[]> MajorTourismCities = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SY"] = ["Damascus", "Aleppo", "Homs", "Latakia", "Hamah", "Tartus"],
        ["AE"] = ["Dubai", "Abu Dhabi", "Sharjah", "Ajman", "Ras Al Khaimah", "Fujairah", "Umm Al Quwain", "Al Ain City"],
        ["LB"] = ["Beirut", "Byblos", "Baalbek", "Tripoli", "Jounieh", "Tyre"],
        ["SA"] = ["Riyadh", "Jeddah", "Makkah", "Madinah", "AlUla", "Dammam"],
        ["JO"] = ["Amman", "Petra", "Aqaba", "Jarash", "Madaba"],
        ["TR"] = ["Istanbul", "Antalya", "Cappadocia", "Izmir", "Bodrum"],
        ["AM"] = ["Yerevan", "Gyumri", "Dilijan", "Sevan", "Garni"]
    };

    public Task<IReadOnlyList<CountryModel>> GetCountriesAsync(string language, CancellationToken cancellationToken) => Cached("reference:countries:" + Language(language), async () =>
        (IReadOnlyList<CountryModel>)await database.Countries.AsNoTracking().OrderBy(item => Language(language) == "ar" ? item.ArabicName : item.EnglishName)
            .Select(item => new CountryModel(item.Code, Language(language) == "ar" ? item.ArabicName : item.EnglishName, item.CurrencyCode)).ToListAsync(cancellationToken), cancellationToken);

    /// <summary>The cache key of a country's city list; the city worker clears it after a refresh.</summary>
    public static string CitiesCacheKey(string countryCode, string language) => $"reference:cities:v5:{countryCode.ToUpperInvariant()}:{Language(language)}";

    /// <summary>Most cities a country lists: GeoNames has up to ~1,900 for one country, too many for a picker.</summary>
    private const int MaxCitiesPerCountry = 300;

    /// <summary>
    /// A country's cities for the destination picker: the main tourism cities first (in the order above), then the rest by
    /// population. Names are Arabic or English as asked; a name shown twice keeps only the larger city.
    /// </summary>
    public Task<IReadOnlyList<CityModel>> GetCitiesAsync(string countryCode, string language, CancellationToken cancellationToken)
    {
        var normalizedCountryCode = countryCode.ToUpperInvariant();
        var arabic = Language(language) == "ar";
        return Cached(CitiesCacheKey(normalizedCountryCode, language), async () =>
        {
            var cities = await database.Cities.AsNoTracking().Where(item => item.CountryCode == normalizedCountryCode)
                .Select(item => new { item.Id, item.EnglishName, item.ArabicName, item.Population }).ToListAsync(cancellationToken);
            var preferred = MajorTourismCities.TryGetValue(normalizedCountryCode, out var names) ? names : [];
            int Rank(string englishName) { var index = Array.FindIndex(preferred, name => name.Equals(englishName, StringComparison.OrdinalIgnoreCase)); return index < 0 ? int.MaxValue : index; }
            return (IReadOnlyList<CityModel>)cities
                .OrderBy(city => Rank(city.EnglishName)).ThenByDescending(city => city.Population ?? -1).ThenBy(city => city.EnglishName, StringComparer.OrdinalIgnoreCase)
                .Select(city => new CityModel(city.Id.ToString(), normalizedCountryCode, arabic ? city.ArabicName : city.EnglishName))
                .DistinctBy(city => city.Name, StringComparer.OrdinalIgnoreCase)
                .Take(MaxCitiesPerCountry).ToList();
        }, cancellationToken);
    }

    public Task<IReadOnlyList<CurrencyRateModel>> GetCurrenciesAsync(string language, CancellationToken cancellationToken) => Cached("reference:currencies:" + Language(language), async () =>
        (IReadOnlyList<CurrencyRateModel>)await (from currency in database.Currencies.AsNoTracking()
                                                  join rate in database.ExchangeRates.AsNoTracking() on currency.Code equals rate.QuoteCurrency into rateGroup
                                                  from rate in rateGroup.DefaultIfEmpty()
                                                  orderby currency.Code == "USD" descending, currency.Code
                                                  select new CurrencyRateModel(currency.Code, Language(language) == "ar" ? currency.ArabicName : currency.EnglishName, currency.Symbol, rate == null || rate.UnitsPerUsd == 0 ? null : rate.UnitsPerUsd, rate == null || rate.UnitsPerUsd == 0 ? null : rate.UpdatedAtUtc, rate == null ? "reference" : rate.Source)).ToListAsync(cancellationToken), cancellationToken);

    public async Task<IReadOnlyList<CountryTravelGuideModel>> GetTravelGuidesAsync(IReadOnlyCollection<string> countryCodes, string nationalityCode, string language, CancellationToken cancellationToken)
    {
        var codes = countryCodes.Select(code => code.Trim().ToUpperInvariant()).Where(code => code.Length == 2).Distinct().ToArray();
        var nationality = nationalityCode.Trim().ToUpperInvariant();
        var ar = Language(language) == "ar";
        var rows = await (from country in database.Countries.AsNoTracking().Where(item => codes.Contains(item.Code))
                          join guide in database.CountryTravelGuides.AsNoTracking() on country.Code equals guide.CountryCode into guides
                          from guide in guides.DefaultIfEmpty()
                          join visa in database.VisaRequirements.AsNoTracking().Where(item => item.NationalityCode == nationality) on country.Code equals visa.DestinationCode into visas
                          from visa in visas.DefaultIfEmpty()
                          select new { country, guide, visa }).ToListAsync(cancellationToken);
        return rows.Select(row => new CountryTravelGuideModel(row.country.Code, ar ? row.country.ArabicName : row.country.EnglishName, row.country.CurrencyCode,
            ReadList(row.guide == null ? "[]" : row.guide.Languages), ReadList(row.guide == null ? "[]" : row.guide.PaymentMethods), ReadList(row.guide == null ? "[]" : row.guide.TransportModes),
            row.guide == null ? (ar ? "لا تتوفر معلومات عادات مؤكدة بعد." : "Verified customs data is not available yet.") : (ar ? row.guide.CultureAr : row.guide.CultureEn),
            row.visa?.Status ?? "unknown", ar ? (row.visa?.NotesAr ?? "تحقق من المصدر الحكومي أو السفارة قبل السفر.") : (row.visa?.NotesEn ?? "Check an official government source or embassy before travel."),
            row.guide?.UpdatedAtUtc ?? DateTimeOffset.MinValue, row.guide?.Source ?? "pending-refresh",
            ReadList(row.guide == null ? "[]" : row.guide.LanguageCodes), row.guide?.CallingCode, row.guide?.FactsSource, row.guide?.FactsUpdatedAtUtc)).ToList();
    }

    private static List<string> ReadList(string value) => JsonSerializer.Deserialize<List<string>>(value, Json) ?? [];

    private async Task<IReadOnlyList<T>> Cached<T>(string key, Func<Task<IReadOnlyList<T>>> factory, CancellationToken cancellationToken)
    {
        var json = await cache.GetStringAsync(key, cancellationToken);
        if (!string.IsNullOrWhiteSpace(json)) return JsonSerializer.Deserialize<List<T>>(json, Json) ?? [];
        var result = await factory();
        await cache.SetStringAsync(key, JsonSerializer.Serialize(result, Json), CacheOptions, cancellationToken);
        return result;
    }
    private static string Language(string language) => language.Equals("ar", StringComparison.OrdinalIgnoreCase) ? "ar" : "en";
}
