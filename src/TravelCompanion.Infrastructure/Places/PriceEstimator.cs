using TravelCompanion.Application.Places;

namespace TravelCompanion.Infrastructure.Places;

/// <summary>The country facts a price estimate needs: its price level against the United States and its currency.</summary>
public sealed record PriceContext(decimal PriceLevel, string Currency, decimal UnitsPerUsd);

/// <summary>
/// Indicative prices without a paid price feed. Each kind of place has a typical United States range; it is scaled by the
/// country's World Bank price level (private consumption PPP over the market rate) and converted to the local currency.
/// OpenStreetMap has no prices, so this is labelled as an estimate everywhere it is shown.
/// </summary>
public static class PriceEstimator
{
    public const string Basis = "World Bank price level × typical US price";

    /// <summary>Travellers pay tourist prices for rooms; very low national price levels understate them.</summary>
    private const decimal MinimumHotelPriceLevel = 0.3m;
    private const decimal MinimumPriceLevel = 0.12m;

    private static readonly Dictionary<string, (decimal Min, decimal Max, string Unit)> UsRanges = new(StringComparer.Ordinal)
    {
        ["restaurant"] = (20, 40, "meal"),
        ["fast_food"] = (10, 16, "meal"),
        ["cafe"] = (6, 12, "drink"),
        ["hostel"] = (30, 55, "night"),
        ["guest_house"] = (70, 120, "night"),
        ["motel"] = (70, 110, "night"),
        ["apartment"] = (90, 160, "night"),
        ["clinic"] = (100, 200, "visit"),
        ["doctors"] = (100, 200, "visit"),
        ["theme_park"] = (50, 90, "visit"),
        ["water_park"] = (35, 60, "visit"),
        ["zoo"] = (20, 35, "visit"),
        ["aquarium"] = (25, 40, "visit"),
    };

    private static readonly (decimal Min, decimal Max)[] HotelByStars = [(100, 170), (60, 90), (80, 120), (110, 170), (170, 280), (300, 550), (450, 800), (600, 1100)];

    public static PriceEstimateModel? Estimate(string subtype, int? stars, bool? fee, PriceContext? context)
    {
        if (context is null) return null;
        (decimal Min, decimal Max, string Unit) range;
        if (subtype == "hotel") { var (min, max) = HotelByStars[stars is >= 1 and <= 7 ? stars.Value : 0]; range = (min, max, "night"); }
        else if (!UsRanges.TryGetValue(subtype, out range)) return null;
        if (fee == false && range.Unit == "visit" && subtype is "theme_park" or "water_park" or "zoo" or "aquarium") return null; // mapped as free

        var level = Math.Max(context.PriceLevel, range.Unit == "night" ? MinimumHotelPriceLevel : MinimumPriceLevel);
        var minUsd = Round(range.Min * level);
        var maxUsd = Round(range.Max * level);
        var rate = context.UnitsPerUsd > 0 ? context.UnitsPerUsd : 1m;
        var currency = context.UnitsPerUsd > 0 ? context.Currency : "USD";
        return new PriceEstimateModel(Round(minUsd * rate), Round(maxUsd * rate), currency, minUsd, maxUsd, range.Unit, Basis);
    }

    /// <summary>Two significant figures, so an estimate does not look more precise than it is (12,345 → 12,000).</summary>
    public static decimal Round(decimal value)
    {
        if (value <= 0) return 0;
        var magnitude = (decimal)Math.Pow(10, Math.Floor(Math.Log10((double)value)) - 1);
        return Math.Round(value / magnitude, MidpointRounding.AwayFromZero) * magnitude;
    }
}
