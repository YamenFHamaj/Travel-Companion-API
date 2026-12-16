using System.Text.Json;
using TravelCompanion.Domain.ReferenceData;
using TravelCompanion.Infrastructure.ReferenceData;

namespace TravelCompanion.UnitTests;

public sealed class CityCatalogTests
{
    private const string Hamah = "170017\tḨamāh\tHamah\tHama,Hamah,حماة,حماه,هاما,ھاما,Χάμα\t35.13179\t36.75783\tP\tPPLA\tSY\t\t10\t\t\t\t460602\t\t";
    private const string Arabkir = "616429\tArabkir\tArabkir\tArabkir,ارابکیر\t40.20406\t44.50591\tP\tPPLX\tAM\t\t11\t\t\t\t119300\t\t";

    [Fact]
    public void ReadsTheAsciiNameArabicNamePopulationAndFeatureCode()
    {
        var city = GeoNamesCityParser.Parse(Hamah);
        Assert.NotNull(city);
        Assert.Equal(170017, city.GeoNameId);
        Assert.Equal("SY", city.CountryCode);
        Assert.Equal("Hamah", city.EnglishName);
        Assert.Equal("حماة", city.ArabicName);
        Assert.Equal(460602, city.Population);
        Assert.Equal(35.13179m, city.Latitude);
        Assert.True(GeoNamesCityParser.IsListed(city.FeatureCode));
    }

    [Fact]
    public void LeavesOutCitySections()
    {
        var section = GeoNamesCityParser.Parse(Arabkir);
        Assert.NotNull(section);
        Assert.False(GeoNamesCityParser.IsListed(section.FeatureCode));
        Assert.Null(section.ArabicName); // the only Arabic-script name is Persian
    }

    [Theory]
    [InlineData("Sharjah,إمارة الشارقة,الشارقة,شارجه,مدينة الشارقة", "الشارقة")]
    [InlineData("Luxor,اقصر,الأقصر,الاقصر", "الأقصر")]
    [InlineData("Dubai,دبى,دبي", "دبي")]
    [InlineData("Paris,Parigi", null)]
    public void PicksTheLikeliestArabicAlternateName(string alternates, string? expected) =>
        Assert.Equal(expected, GeoNamesCityParser.PickArabicName(alternates));

    [Fact]
    public void ReadsOneWikidataLabelPerGeoNamesId()
    {
        using var document = JsonDocument.Parse("""
            {"results":{"bindings":[
              {"gn":{"value":"250441"},"ar":{"value":"عمّان"}},
              {"gn":{"value":"250441"},"ar":{"value":"محافظة العاصمة عمان"}},
              {"gn":{"value":"bad"},"ar":{"value":"x"}}]}}
            """);
        var labels = WikidataArabicLabels.Parse(document.RootElement);
        Assert.Equal("عمان", Assert.Single(labels).Value);
        Assert.Contains("\"250441\"", WikidataArabicLabels.Query([250441]), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("عَمَّان", "عمان")]
    [InlineData("ريو غراندي، ريو غراندي دو سول", "ريو غراندي")]
    [InlineData("صور (لبنان)", "صور")]
    [InlineData("محافظة إدلب", null)]
    [InlineData("مدينة عيسى", "مدينة عيسى")]
    public void CleansWikidataLabels(string label, string? expected) => Assert.Equal(expected, WikidataArabicLabels.Clean(label));

    [Fact]
    public void KeepsCuratedArabicNamesAndReplacesGuesses()
    {
        var curated = new City(Guid.NewGuid(), "SY", "Damascus", "دمشق");
        curated.SetArabicName("دمشق الشام", CityNameSources.Wikidata);
        Assert.Equal("دمشق", curated.ArabicName);

        var imported = new City(Guid.NewGuid(), "SY", "Ḩamāh", "Ḩamāh");
        imported.ApplyGeoNames(170017, "Hamah", 35.13m, 36.75m, 460602);
        Assert.Equal("Hamah", imported.EnglishName);
        Assert.Equal("Hamah", imported.ArabicName);
        imported.SetArabicName("حماه", CityNameSources.GeoNames);
        imported.SetArabicName("حماة", CityNameSources.Wikidata);
        Assert.Equal("حماة", imported.ArabicName);
        Assert.Equal(CityNameSources.Wikidata, imported.ArabicNameSource);
    }
}
