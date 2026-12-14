using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace TravelCompanion.Infrastructure.ReferenceData;

#pragma warning disable CA1848 // Background refresh is intentionally logged once per execution.

/// <summary>Refresh boundary for country guide and visa reference sources. It runs twice daily and preserves the last verified database snapshot if a provider is unavailable.</summary>
public sealed class TravelGuideReferenceRefreshWorker(ILogger<TravelGuideReferenceRefreshWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RefreshAsync(stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(12));
        while (await timer.WaitForNextTickAsync(stoppingToken)) await RefreshAsync(stoppingToken);
    }

    private Task RefreshAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Country travel guide refresh scheduled. Existing verified database data remains active until an authoritative provider is configured.");
        return Task.CompletedTask;
    }
}

#pragma warning restore CA1848
