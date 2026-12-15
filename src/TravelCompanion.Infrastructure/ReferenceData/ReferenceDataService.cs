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
    private static readonly string[] UnitedArabEmirates = ["Abu Dhabi", "Dubai", "Sharjah", "Ajman", "Umm Al Quwain", "Ras Al Khaimah", "Fujairah"];
    private static readonly Dictionary<string, string[]> MajorTourismCities = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SY"] = ["Damascus", "Aleppo", "Homs", "Latakia", "Hama", "Tartus"],
        ["AE"] = UnitedArabEmirates,
        ["LB"] = ["Beirut", "Byblos", "Baalbek", "Tripoli", "Jounieh", "Tyre"],
        ["SA"] = ["Riyadh", "Jeddah", "Makkah", "Madinah", "AlUla", "Dammam"],
        ["JO"] = ["Amman", "Petra", "Aqaba", "Jerash", "Madaba"],
        ["TR"] = ["Istanbul", "Antalya", "Cappadocia", "Izmir", "Bodrum"],
        ["AM"] = ["Yerevan", "Gyumri", "Dilijan", "Sevan", "Garni"]
    };

    public Task<IReadOnlyList<CountryModel>> GetCountriesAsync(string language, CancellationToken cancellationToken) => Cached("reference:countries:" + Language(language), async () =>
        (IReadOnlyList<CountryModel>)await database.Countries.AsNoTracking().OrderBy(item => Language(language) == "ar" ? item.ArabicName : item.EnglishName)
            .Select(item => new CountryModel(item.Code, Language(language) == "ar" ? item.ArabicName : item.EnglishName, item.CurrencyCode)).ToListAsync(cancellationToken), cancellationToken);

    public Task<IReadOnlyList<CityModel>> GetCitiesAsync(string countryCode, string language, CancellationToken cancellationToken)
    {
        var normalizedCountryCode = countryCode.ToUpperInvariant();
        return Cached($"reference:cities:v4:{normalizedCountryCode}:{Language(language)}", async () =>
        {
            var cities = await database.Cities.AsNoTracking().Where(item => item.CountryCode == normalizedCountryCode)
                .Select(item => new CityModel(item.Id.ToString(), item.CountryCode, Language(language) == "ar" ? item.ArabicName : item.EnglishName)).ToListAsync(cancellationToken);
            if (MajorTourismCities.TryGetValue(normalizedCountryCode, out var preferred))
            {
                var prioritized = preferred.Select(name => cities.FirstOrDefault(city => city.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || city.Name.Equals(ArabicEmirateName(name), StringComparison.Ordinal)) is { } city
                    ? city with { Name = Language(language) == "ar" ? ArabicEmirateName(name) : name }
                    : null).Where(city => city is not null).Cast<CityModel>().ToList();
                return (IReadOnlyList<CityModel>)(prioritized.Count > 0 ? prioritized : cities.OrderBy(city => city.Name).Take(12).ToList());
            }
            return (IReadOnlyList<CityModel>)cities.OrderBy(city => city.Name).Take(12).ToList();
        }, cancellationToken);
    }

    private static string ArabicEmirateName(string name) => name switch { "Abu Dhabi" => "أبو ظبي", "Dubai" => "دبي", "Sharjah" => "الشارقة", "Ajman" => "عجمان", "Umm Al Quwain" => "أم القيوين", "Ras Al Khaimah" => "رأس الخيمة", "Fujairah" => "الفجيرة", _ => name };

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
