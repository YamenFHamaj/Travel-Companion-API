using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TravelCompanion.Application.Administration;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.ReferenceData;

#pragma warning disable CA1848
#pragma warning disable CA1873 // Logged once per refresh. // A dedicated logging source generator can be introduced with the production observability package.

/// <summary>
/// Refreshes USD reference rates twice a day. The primary source is ExchangeRate-API's open endpoint (no key, daily, 160+
/// currencies, attribution required), because Frankfurter (ECB) has no rates for AED, SAR, AMD, SYP, EGP, JOD or LBP,
/// which left those currencies on their seed values. Frankfurter is the fallback when the primary is down.
/// </summary>
public sealed class ExchangeRateRefreshWorker(IServiceScopeFactory scopeFactory, IHttpClientFactory httpClientFactory, ILogger<ExchangeRateRefreshWorker> logger) : ScheduledReferenceWorker(scopeFactory, logger)
{
    protected override TimeSpan RefreshInterval => TimeSpan.FromHours(12);

    protected override async Task RefreshAsync(CancellationToken cancellationToken)
    {
        using var scope = ScopeFactory.CreateScope();
        var telemetry = scope.ServiceProvider.GetRequiredService<IWorkerTelemetry>();
        Guid? jobId = null;
        try
        {
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();
            jobId = await telemetry.StartJobAsync(nameof(ExchangeRateRefreshWorker), "ExchangeRateRefresh", $"{PrimarySource}, {FallbackSource}", cancellationToken);
            var (source, payload) = await FetchAsync(cancellationToken);
            using var _ = payload;
            var rates = payload.RootElement.GetProperty("rates");
            var refreshedAt = DateTimeOffset.UtcNow;
            var existing = await database.ExchangeRates.ToListAsync(cancellationToken);
            var existingByCode = existing.ToDictionary(rate => rate.QuoteCurrency, StringComparer.OrdinalIgnoreCase);
            var supportedCodes = await database.Currencies.Select(currency => currency.Code).ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);
            var updated = 0;
            var missing = new List<string>();
            foreach (var rate in existing)
            {
                if (rate.QuoteCurrency == "USD") { rate.Update(1m, refreshedAt, source); continue; }
                if (rates.TryGetProperty(rate.QuoteCurrency, out var value) && value.TryGetDecimal(out var decimalRate) && decimalRate > 0) { rate.Update(decimalRate, refreshedAt, source); updated++; }
                else missing.Add(rate.QuoteCurrency);
            }
            foreach (var item in rates.EnumerateObject())
            {
                if (!supportedCodes.Contains(item.Name) || existingByCode.ContainsKey(item.Name) || !item.Value.TryGetDecimal(out var decimalRate) || decimalRate <= 0) continue;
                database.ExchangeRates.Add(new TravelCompanion.Domain.ReferenceData.ExchangeRate(item.Name, decimalRate, refreshedAt, source));
                updated++;
            }
            await database.SaveChangesAsync(cancellationToken);
            await cache.RemoveAsync("reference:currencies:ar", cancellationToken);
            await cache.RemoveAsync("reference:currencies:en", cancellationToken);
            var gaps = missing.Count == 0 ? string.Empty : $" No rate from {source} for {string.Join(", ", missing)}; previous values kept.";
            await telemetry.CompleteJobAsync(jobId.Value, $"Updated {updated} exchange rates from {source}.{gaps}", cancellationToken);
            logger.LogInformation("USD exchange rates refreshed from {Source}: {Updated} updated.", source, updated);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception error)
        {
            try { if (jobId.HasValue) await telemetry.FailJobAsync(jobId.Value, error, CancellationToken.None); } catch { }
            logger.LogWarning(error, "Exchange-rate refresh failed; cached database rates remain active.");
        }
    }

    public const string PrimarySource = "exchangerate-api.com";
    public const string FallbackSource = "frankfurter";

    private async Task<(string Source, JsonDocument Payload)> FetchAsync(CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient("exchange-rates");
        try
        {
            var primary = await GetRatesAsync(client, "https://open.er-api.com/v6/latest/USD", cancellationToken);
            if (primary.RootElement.TryGetProperty("result", out var result) && result.GetString() == "success") return (PrimarySource, primary);
            primary.Dispose();
            throw new InvalidOperationException("ExchangeRate-API did not report success.");
        }
        catch (Exception error) when (error is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(error, "ExchangeRate-API unavailable; using Frankfurter.");
            return (FallbackSource, await GetRatesAsync(client, "https://api.frankfurter.dev/v1/latest?base=USD", cancellationToken));
        }
    }

    private static async Task<JsonDocument> GetRatesAsync(HttpClient client, string url, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"{new Uri(url).Host} returned {(int)response.StatusCode}.");
        var payload = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        if (!payload.RootElement.TryGetProperty("rates", out var rates) || rates.ValueKind != JsonValueKind.Object)
        {
            payload.Dispose();
            throw new InvalidOperationException($"{new Uri(url).Host} response did not contain rates.");
        }
        return payload;
    }
}
#pragma warning restore CA1873
#pragma warning restore CA1848
