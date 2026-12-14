using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TravelCompanion.Domain.ReferenceData;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.ReferenceData;

public static class DevelopmentReferenceDataSeeder
{
    private const string DefaultLanguages = "[\"Official language: verify before travel\"]";
    private const string DefaultPayments = "[\"Cash\",\"Card: verify acceptance\"]";
    private const string DefaultTransport = "[\"Local transit: verify operator\",\"Taxi / ride-hailing: verify availability\"]";
    private static readonly (string Code, string English, string Arabic, string Symbol, decimal Rate)[] CurrencySeed = [
        ("USD","US Dollar","دولار أمريكي","$",1m),("EUR","Euro","يورو","€",.92m),("AED","UAE Dirham","درهم إماراتي","د.إ",3.6725m),("SAR","Saudi Riyal","ريال سعودي","ر.س",3.75m),("GBP","British Pound","جنيه إسترليني","£",.79m),("JPY","Japanese Yen","ين ياباني","¥",150m),("TRY","Turkish Lira","ليرة تركية","₺",35m),("AMD","Armenian Dram","درام أرميني","֏",390m),("SYP","Syrian Pound","ليرة سورية","ل.س",13000m),("EGP","Egyptian Pound","جنيه مصري","ج.م",48m),("JOD","Jordanian Dinar","دينار أردني","د.أ",.709m),("LBP","Lebanese Pound","ليرة لبنانية","ل.ل",89500m)
    ];
    private static readonly (string Country, string English, string Arabic)[] CitySeed = [
        ("AM","Yerevan","يريفان"),("AM","Gyumri","غيومري"),("AM","Dilijan","ديليجان"),("AM","Sevan","سيفان"),("AM","Garni","غارني"),("AE","Dubai","دبي"),("AE","Abu Dhabi","أبو ظبي"),("AE","Sharjah","الشارقة"),("AE","Ajman","عجمان"),("AE","Umm Al Quwain","أم القيوين"),("AE","Ras Al Khaimah","رأس الخيمة"),("AE","Fujairah","الفجيرة"),("SA","Riyadh","الرياض"),("SA","Jeddah","جدة"),("SY","Damascus","دمشق"),("SY","Aleppo","حلب"),("TR","Istanbul","إسطنبول"),("TR","Antalya","أنطاليا"),("IT","Rome","روما"),("IT","Florence","فلورنسا"),("FR","Paris","باريس"),("ES","Barcelona","برشلونة"),("GB","London","لندن"),("JP","Tokyo","طوكيو"),("US","New York","نيويورك")
    ];
    public static async Task SeedAsync(AppDbContext database, CancellationToken cancellationToken)
    {
        if (!await database.Countries.AnyAsync(cancellationToken))
        {
            var regions = CultureInfo.GetCultures(CultureTypes.SpecificCultures).Select(c => new RegionInfo(c.Name)).GroupBy(r => r.TwoLetterISORegionName).Select(g => g.First()).Where(r => r.TwoLetterISORegionName.Length == 2).OrderBy(r => r.TwoLetterISORegionName);
            foreach (var region in regions)
            {
                var englishName = region.EnglishName;
                database.Countries.Add(new Country(region.TwoLetterISORegionName, englishName, englishName, region.ISOCurrencySymbol.Length == 3 ? region.ISOCurrencySymbol : "USD"));
            }
        }
        var knownCurrencyCodes = await database.Currencies
            .AsNoTracking()
            .Select(currency => currency.Code)
            .ToHashSetAsync(cancellationToken);
        var currencyRegions = CultureInfo.GetCultures(CultureTypes.SpecificCultures).Select(c => new RegionInfo(c.Name)).GroupBy(r => r.ISOCurrencySymbol).Select(g => g.First()).Where(r => r.ISOCurrencySymbol.Length == 3);
        foreach (var region in currencyRegions)
            if (knownCurrencyCodes.Add(region.ISOCurrencySymbol))
                database.Currencies.Add(new Currency(region.ISOCurrencySymbol, region.CurrencyEnglishName, region.CurrencyNativeName, region.CurrencySymbol));
        foreach (var item in CurrencySeed) if (knownCurrencyCodes.Add(item.Code)) database.Currencies.Add(new Currency(item.Code, item.English, item.Arabic, item.Symbol));
        foreach (var item in CurrencySeed) if (!await database.ExchangeRates.AnyAsync(x => x.QuoteCurrency == item.Code, cancellationToken)) database.ExchangeRates.Add(new ExchangeRate(item.Code, item.Rate, DateTimeOffset.UtcNow, "development-seed"));
        foreach (var item in CitySeed) if (!await database.Cities.AnyAsync(x => x.CountryCode == item.Country && x.EnglishName == item.English, cancellationToken)) database.Cities.Add(new City(Guid.NewGuid(), item.Country, item.English, item.Arabic));
        await database.SaveChangesAsync(cancellationToken);
        var countryCodes = await database.Countries.AsNoTracking().Select(item => item.Code).ToListAsync(cancellationToken);
        foreach (var countryCode in countryCodes)
            if (!await database.CountryTravelGuides.AnyAsync(item => item.CountryCode == countryCode, cancellationToken))
                database.CountryTravelGuides.Add(new CountryTravelGuide(countryCode, DefaultLanguages, DefaultPayments, DefaultTransport, "تحقق من الآداب المحلية وقواعد التصوير من المصدر الرسمي قبل السفر.", "Verify local customs and photography rules with an official source before travel.", DateTimeOffset.UtcNow, "development-seed"));
        await database.SaveChangesAsync(cancellationToken);
    }
}
