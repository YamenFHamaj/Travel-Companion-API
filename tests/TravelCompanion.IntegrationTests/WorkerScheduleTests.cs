using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TravelCompanion.Infrastructure.Administration;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.IntegrationTests;

public sealed class WorkerScheduleTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(12);
    private static readonly TimeSpan RetryAfter = TimeSpan.FromHours(1);

    [Fact]
    public async Task RefreshesOnlyWhenTheLastSuccessIsOldAndNoRecentAttemptFailed()
    {
        var connectionString = Environment.GetEnvironmentVariable("TEST_DATABASE_URL");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
        await using var database = new AppDbContext(options);
        await database.Database.MigrateAsync();
        var clock = new Clock(new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var telemetry = new WorkerTelemetry(database, clock);
        var worker = $"TestWorker{Guid.NewGuid():N}";

        Assert.True(await telemetry.IsDueAsync(worker, Interval, RetryAfter, CancellationToken.None), "never ran");

        var job = await telemetry.StartJobAsync(worker, "Test", "test", CancellationToken.None);
        await telemetry.CompleteJobAsync(job, "ok", CancellationToken.None);
        clock.Advance(TimeSpan.FromHours(2));
        Assert.False(await telemetry.IsDueAsync(worker, Interval, RetryAfter, CancellationToken.None), "a restart soon after a success does not download again");

        clock.Advance(TimeSpan.FromHours(11));
        Assert.True(await telemetry.IsDueAsync(worker, Interval, RetryAfter, CancellationToken.None), "due once the interval passed");

        var failed = await telemetry.StartJobAsync(worker, "Test", "test", CancellationToken.None);
        await telemetry.FailJobAsync(failed, new HttpRequestException("down"), CancellationToken.None);
        clock.Advance(TimeSpan.FromMinutes(30));
        Assert.False(await telemetry.IsDueAsync(worker, Interval, RetryAfter, CancellationToken.None), "a failing source is not retried every tick");
        clock.Advance(TimeSpan.FromMinutes(31));
        Assert.True(await telemetry.IsDueAsync(worker, Interval, RetryAfter, CancellationToken.None), "retried after the back-off");
    }

    [Fact]
    public async Task AdminSeesEachWorkerOnceAndHealthyBetweenJobs()
    {
        var connectionString = Environment.GetEnvironmentVariable("TEST_DATABASE_URL");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
        await using var database = new AppDbContext(options);
        await database.Database.MigrateAsync();
        var clock = new Clock(DateTimeOffset.UtcNow);
        var worker = $"TestWorker{Guid.NewGuid():N}";
        database.WorkerInstances.Add(new TravelCompanion.Domain.Administration.WorkerInstance($"{worker}:old-process", worker, "api-worker", clock.GetUtcNow().AddDays(-2)));
        await database.SaveChangesAsync();

        await new WorkerTelemetry(database, clock).HeartbeatAsync(worker, CancellationToken.None);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var workers = (await new AdminMonitoringService(database, clock, cache).GetWorkersAsync(CancellationToken.None)).Where(item => item.Name == worker).ToList();

        var only = Assert.Single(workers);
        Assert.Equal("Healthy", only.Status);
        Assert.NotEqual($"{worker}:old-process", only.Id);
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset current = now;
        public override DateTimeOffset GetUtcNow() => current;
        public void Advance(TimeSpan by) => current += by;
    }
}
