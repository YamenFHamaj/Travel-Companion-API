using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TravelCompanion.Application.Administration;

namespace TravelCompanion.Infrastructure.ReferenceData;

#pragma warning disable CA1848 // Logged at most once per tick.

/// <summary>
/// Runs a reference-data refresh on a schedule kept in the database, not in memory.
/// Every <see cref="TickInterval"/> the worker reports a heartbeat (so the admin dashboard sees it alive between jobs)
/// and refreshes only when the last completed job is older than <see cref="RefreshInterval"/>. Hosts that restart often,
/// such as a free Render instance that sleeps, therefore do not re-download every dataset on each start.
/// </summary>
public abstract class ScheduledReferenceWorker(IServiceScopeFactory scopeFactory, ILogger logger) : BackgroundService
{
    public static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(5);

    protected IServiceScopeFactory ScopeFactory { get; } = scopeFactory;

    /// <summary>Wait after a job started (including a failed one) before trying again.</summary>
    protected static readonly TimeSpan RetryAfterFailure = TimeSpan.FromHours(1);

    protected abstract TimeSpan RefreshInterval { get; }

    /// <summary>The refresh itself. It records its own job and must not throw.</summary>
    protected abstract Task RefreshAsync(CancellationToken cancellationToken);

    private string WorkerName => GetType().Name;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TickInterval);
        do
        {
            await TickAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task TickAsync(CancellationToken cancellationToken)
    {
        bool due;
        try
        {
            using var scope = ScopeFactory.CreateScope();
            var telemetry = scope.ServiceProvider.GetRequiredService<IWorkerTelemetry>();
            await telemetry.HeartbeatAsync(WorkerName, cancellationToken);
            due = await telemetry.IsDueAsync(WorkerName, RefreshInterval, RetryAfterFailure, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { return; }
        catch (Exception error)
        {
            logger.LogWarning(error, "{Worker} could not reach the database; it will try again in {Minutes} minutes.", WorkerName, TickInterval.TotalMinutes);
            return;
        }
        if (due) await RefreshAsync(cancellationToken);
    }
}

#pragma warning restore CA1848
