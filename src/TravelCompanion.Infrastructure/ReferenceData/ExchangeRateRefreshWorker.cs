using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.ReferenceData;

#pragma warning disable CA1848 // A dedicated logging source generator can be introduced with the production observability package.

/// <summary>Refreshes USD reference rates periodically. A provider can be replaced without changing API consumers.</summary>
public sealed class ExchangeRateRefreshWorker(IServiceScopeFactory scopeFactory, IHttpClientFactory httpClientFactory, ILogger<ExchangeRateRefreshWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RefreshAsync(stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(12));
        while (await timer.WaitForNextTickAsync(stoppingToken)) await RefreshAsync(stoppingToken);
    }

    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();
            using var response = await httpClientFactory.CreateClient("exchange-rates").GetAsync("https://api.frankfurter.app/latest?from=USD", cancellationToken);
            if (!response.IsSuccessStatusCode) return;
            using var payload = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(cancellationToken));
            if (!payload.RootElement.TryGetProperty("rates", out var rates)) return;
            var refreshedAt = DateTimeOffset.UtcNow;
            var existing = await database.ExchangeRates.ToListAsync(cancellationToken);
            var existingByCode = existing.ToDictionary(rate => rate.QuoteCurrency, StringComparer.OrdinalIgnoreCase);
            var supportedCodes = await database.Currencies.Select(currency => currency.Code).ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);
            foreach (var rate in existing)
            {
                if (rate.QuoteCurrency == "USD") { rate.Update(1m, refreshedAt, "frankfurter"); continue; }
                if (rates.TryGetProperty(rate.QuoteCurrency, out var value) && value.TryGetDecimal(out var decimalRate)) rate.Update(decimalRate, refreshedAt, "frankfurter");
            }
            foreach (var item in rates.EnumerateObject())
            {
                if (!supportedCodes.Contains(item.Name) || existingByCode.ContainsKey(item.Name) || !item.Value.TryGetDecimal(out var decimalRate)) continue;
                database.ExchangeRates.Add(new TravelCompanion.Domain.ReferenceData.ExchangeRate(item.Name, decimalRate, refreshedAt, "frankfurter"));
            }
            await database.SaveChangesAsync(cancellationToken);
            await cache.RemoveAsync("reference:currencies:ar", cancellationToken);
            await cache.RemoveAsync("reference:currencies:en", cancellationToken);
            logger.LogInformation("USD exchange-rate cache refreshed.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception error) { logger.LogWarning(error, "Exchange-rate refresh failed; cached database rates remain active."); }
    }
}
#pragma warning restore CA1848
