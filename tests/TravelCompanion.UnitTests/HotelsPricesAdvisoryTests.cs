using System.Text.Json;
using TravelCompanion.Domain.Places;
using TravelCompanion.Infrastructure.Places;
using TravelCompanion.Infrastructure.ReferenceData;

namespace TravelCompanion.UnitTests;

public sealed class HotelsPricesAdvisoryTests
{
    private static readonly PriceContext Armenia = new(0.41m, "AMD", 390m);

    [Fact]
    public void MapsHotelsWithStarsAndFees()
    {
        var hotel = new Dictionary<string, string> { ["tourism"] = "hotel", ["name"] = "Ani Plaza", ["stars"] = "4S" };
        Assert.Equal((NearbyServiceKind.Hotels, "hotel"), OverpassQueries.Classify(hotel));
        Assert.Equal(4, OverpassQueries.Stars(hotel));
        Assert.Null(OverpassQueries.Classify(new Dictionary<string, string> { ["tourism"] = "hotel" }));
        Assert.Null(OverpassQueries.Stars(new Dictionary<string, string> { ["stars"] = "unknown" }));
        Assert.True(OverpassQueries.Fee(new Dictionary<string, string> { ["fee"] = "yes" }));
        Assert.False(OverpassQueries.Fee(new Dictionary<string, string> { ["fee"] = "No" }));
        Assert.Contains("\"tourism\"~\"^(theme_park|zoo|aquarium|hotel|hostel|guest_house|motel|apartment)$\"", OverpassQueries.Amenities(40.1m, 44.4m, 40.2m, 44.6m), StringComparison.Ordinal);
    }

    [Fact]
    public void EstimatesPricesFromThePriceLevelInTheLocalCurrency()
    {
        var meal = PriceEstimator.Estimate("restaurant", null, null, Armenia);
        Assert.NotNull(meal);
        Assert.Equal("AMD", meal.Currency);
        Assert.Equal("meal", meal.Unit);
        Assert.Equal(8.2m, meal.MinUsd);   // 20 × 0.41
        Assert.Equal(16m, meal.MaxUsd);    // 40 × 0.41 = 16.4
        Assert.Equal(3200m, meal.Min);     // 8.2 × 390 = 3198

        var fiveStar = PriceEstimator.Estimate("hotel", 5, null, Armenia)!;
        var unrated = PriceEstimator.Estimate("hotel", null, null, Armenia)!;
        Assert.True(fiveStar.MinUsd > unrated.MaxUsd);
        Assert.Equal("night", fiveStar.Unit);

        Assert.Null(PriceEstimator.Estimate("pharmacy", null, null, Armenia));
        Assert.Null(PriceEstimator.Estimate("zoo", null, false, Armenia));
        Assert.Null(PriceEstimator.Estimate("restaurant", null, null, null));
        Assert.Equal("USD", PriceEstimator.Estimate("cafe", null, null, new PriceContext(0.5m, "XYZ", 0m))!.Currency);
    }

    [Theory]
    [InlineData(12345, 12000)]
    [InlineData(8.24, 8.2)]
    [InlineData(0.4, 0.4)]
    public void RoundsToTwoSignificantFigures(decimal value, decimal expected) => Assert.Equal(expected, PriceEstimator.Round(value));

    [Fact]
    public void ComputesPriceLevelsForTheLatestCommonYear()
    {
        using var ppp = JsonDocument.Parse("""[{"page":1},[{"country":{"id":"SY"},"date":"2021","value":506.8},{"country":{"id":"SY"},"date":"2020","value":400},{"country":{"id":"1A"},"date":"2021","value":1}]]""");
        using var rates = JsonDocument.Parse("""[{"page":1},[{"country":{"id":"SY"},"date":"2022","value":2505.7},{"country":{"id":"SY"},"date":"2020","value":1256},{"country":{"id":"SY"},"date":"2021","value":null}]]""");
        var levels = CountryPriceLevelRefreshWorker.PriceLevels(CountryPriceLevelRefreshWorker.ParseIndicator(ppp.RootElement), CountryPriceLevelRefreshWorker.ParseIndicator(rates.RootElement));
        var syria = Assert.Single(levels);
        Assert.Equal(2020, syria.Value.Year);
        Assert.Equal(400m / 1256m, syria.Value.Level);
    }

    [Fact]
    public void ReadsFcdoAdviceAsLevelsAndPlainSections()
    {
        using var page = JsonDocument.Parse("""
            {"public_updated_at":"2026-11-18T16:36:20Z","details":{"alert_status":["avoid_all_travel_to_parts","avoid_all_but_essential_travel_to_parts"],
             "parts":[{"slug":"warnings-and-insurance","title":"Warnings and insurance","body":"<h2>Areas where FCDO advises against travel</h2><ul><li>Haret Hraik</li><li>Burj&nbsp;Al Barajneh</li></ul><p>Check &amp; plan.</p>"},
                      {"slug":"getting-help","title":"Getting help","body":"<p>Call us</p>"}]}}
            """);
        var (statuses, sections, published) = TravelAdvisoryService.Parse(page.RootElement);
        Assert.Equal("parts", TravelAdvisoryService.Level(statuses));
        Assert.Equal("none", TravelAdvisoryService.Level([]));
        Assert.Equal("whole", TravelAdvisoryService.Level(["avoid_all_travel_to_whole_country", "avoid_all_travel_to_parts"]));
        var warnings = Assert.Single(sections);
        Assert.Equal("Areas where FCDO advises against travel\n• Haret Hraik\n• Burj Al Barajneh\nCheck & plan.", warnings.Text);
        Assert.Equal(2026, published!.Value.Year);
    }
}
