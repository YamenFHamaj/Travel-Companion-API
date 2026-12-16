using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TravelCompanion.Application.Administration;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.ReferenceData;

#pragma warning disable CA1848 // Logged once per refresh.
#pragma warning disable CA1873 // The count is only computed after a completed refresh.

/// <summary>
/// Imports each country's price level from the World Bank (CC BY 4.0): the PPP conversion factor for private consumption
/// (PA.NUS.PRVT.PP) divided by the official exchange rate (PA.NUS.FCRF) of the same year. 1.0 means US prices; 0.4 means
/// things cost about 40% of US prices. Used for indicative restaurant, hotel and consultation prices. The data is annual.
/// </summary>
public sealed class CountryPriceLevelRefreshWorker(IServiceScopeFactory scopeFactory, IHttpClientFactory httpClientFactory, ILogger<CountryPriceLevelRefreshWorker> logger) : ScheduledReferenceWorker(scopeFactory, logger)
{
    public const string ProviderName = "World Bank (CC BY 4.0)";
    protected override TimeSpan RefreshInterval => TimeSpan.FromDays(30);

    protected override async Task RefreshAsync(CancellationToken cancellationToken)
    {
        using var scope = ScopeFactory.CreateScope();
        var telemetry = scope.ServiceProvider.GetRequiredService<IWorkerTelemetry>();
        Guid? jobId = null;
        try
        {
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            jobId = await telemetry.StartJobAsync(nameof(CountryPriceLevelRefreshWorker), "CountryPriceLevelRefresh", ProviderName, cancellationToken);
            var client = httpClientFactory.CreateClient("country-reference");
            var ppp = await IndicatorAsync(client, "PA.NUS.PRVT.PP", cancellationToken);
            var exchange = await IndicatorAsync(client, "PA.NUS.FCRF", cancellationToken);
            var levels = PriceLevels(ppp, exchange);
            var countries = await database.Countries.ToListAsync(cancellationToken);
            var updated = 0;
            foreach (var country in countries)
                if (levels.TryGetValue(country.Code, out var level)) { country.SetPriceLevel(level.Level, level.Year); updated++; }
            if (updated == 0) throw new InvalidOperationException("The World Bank returned no price levels for supported countries.");
            await database.SaveChangesAsync(cancellationToken);
            await telemetry.CompleteJobAsync(jobId.Value, $"Updated price levels for {updated} countries. Attribution: World Bank (CC BY 4.0).", cancellationToken);
            logger.LogInformation("Imported price levels for {CountryCount} countries.", updated);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception error)
        {
            try { if (jobId.HasValue) await telemetry.FailJobAsync(jobId.Value, error, CancellationToken.None); } catch { }
            logger.LogWarning(error, "Price-level refresh failed; stored price levels remain active.");
        }
    }

    /// <summary>The ratio for the latest year that has both values, per ISO 3166 alpha-2 code.</summary>
    public static Dictionary<string, (decimal Level, int Year)> PriceLevels(Dictionary<string, Dictionary<int, decimal>> ppp, Dictionary<string, Dictionary<int, decimal>> exchange)
    {
        var levels = new Dictionary<string, (decimal, int)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, byYear) in ppp)
        {
            if (!exchange.TryGetValue(code, out var rates)) continue;
            var year = byYear.Keys.Where(item => rates.TryGetValue(item, out var rate) && rate > 0).DefaultIfEmpty().Max();
            if (year == 0) continue;
            levels[code] = (byYear[year] / rates[year], year);
        }
        return levels;
    }

    /// <summary>Values from 2015 on, per country and year.</summary>
    public static Dictionary<string, Dictionary<int, decimal>> ParseIndicator(JsonElement root)
    {
        var values = new Dictionary<string, Dictionary<int, decimal>>(StringComparer.OrdinalIgnoreCase);
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() < 2 || root[1].ValueKind != JsonValueKind.Array) return values;
        foreach (var row in root[1].EnumerateArray())
        {
            var code = row.GetProperty("country").GetProperty("id").GetString();
            if (code is not { Length: 2 } || row.GetProperty("value").ValueKind != JsonValueKind.Number) continue;
            if (!int.TryParse(row.GetProperty("date").GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var year)) continue;
            if (!values.TryGetValue(code, out var byYear)) values[code] = byYear = [];
            byYear[year] = row.GetProperty("value").GetDecimal();
        }
        return values;
    }

    private static async Task<Dictionary<string, Dictionary<int, decimal>>> IndicatorAsync(HttpClient client, string indicator, CancellationToken cancellationToken)
    {
        var url = $"https://api.worldbank.org/v2/country/all/indicator/{indicator}?format=json&date=2015:{DateTime.UtcNow.Year}&per_page=20000";
        using var response = await client.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"World Bank returned {(int)response.StatusCode} for {indicator}.");
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var values = ParseIndicator(document.RootElement);
        if (values.Count == 0) throw new InvalidOperationException($"World Bank indicator {indicator} returned no data.");
        return values;
    }
}

#pragma warning restore CA1873
#pragma warning restore CA1848
