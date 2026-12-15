using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TravelCompanion.Application.Administration;
using TravelCompanion.Domain.Administration;
using TravelCompanion.Domain.Trips;
using TravelCompanion.Infrastructure.Persistence;
using TravelCompanion.Infrastructure.ReferenceData;

namespace TravelCompanion.Infrastructure.Administration;

public sealed class AdminMonitoringService(AppDbContext database, TimeProvider timeProvider, IMemoryCache memoryCache) : IAdminMonitoringService
{
    /// <summary>Workers beat every <see cref="ScheduledReferenceWorker.TickInterval"/>; three missed beats mark one unhealthy.</summary>
    private static readonly TimeSpan WorkerHealthWindow = ScheduledReferenceWorker.TickInterval * 3;

    public async Task<AdminOverviewModel> GetOverviewAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var today = now.UtcDateTime.Date;
        var staleBefore = now.AddDays(-90);
        var totalJobs = await database.ReferenceRefreshJobs.CountAsync(job => job.CreatedAtUtc >= today, cancellationToken);
        var successful = await database.ReferenceRefreshJobs.CountAsync(job => job.CreatedAtUtc >= today && job.Status == ReferenceJobStatuses.Completed, cancellationToken);
        var failed = await database.ReferenceRefreshJobs.CountAsync(job => job.CreatedAtUtc >= today && job.Status == ReferenceJobStatuses.Failed, cancellationToken);
        var completed = await database.ReferenceRefreshJobs.Where(job => job.CreatedAtUtc >= today && job.CompletedAtUtc != null && job.StartedAtUtc != null).Select(job => new { job.StartedAtUtc, job.CompletedAtUtc }).ToListAsync(cancellationToken);
        var durations = completed.Select(job => (job.CompletedAtUtc!.Value - job.StartedAtUtc!.Value).TotalSeconds).ToList();
        var guideCount = await database.CountryTravelGuides.CountAsync(cancellationToken);
        return new(
            await database.Countries.CountAsync(cancellationToken), guideCount,
            await database.CountryTravelGuides.CountAsync(guide => guide.UpdatedAtUtc < staleBefore, cancellationToken),
            totalJobs, successful, failed,
            await database.WorkerInstances.Where(worker => worker.LastHeartbeatAtUtc >= now - WorkerHealthWindow).Select(worker => worker.Name).Distinct().CountAsync(cancellationToken),
            totalJobs == 0 ? 0 : Math.Round(successful * 100m / totalJobs, 1),
            durations.Count == 0 ? null : Math.Round(durations.Average(), 2));
    }

    public async Task<IReadOnlyList<AdminWorkerModel>> GetWorkersAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var healthySince = now - WorkerHealthWindow;
        var instances = await database.WorkerInstances.AsNoTracking().ToListAsync(cancellationToken);
        // Every restart starts a new process id; show only each worker's latest instance, not the ones that were replaced.
        return instances.GroupBy(worker => worker.Name).Select(group => group.MaxBy(worker => worker.LastHeartbeatAtUtc)!).OrderBy(worker => worker.Name)
            .Select(worker => new AdminWorkerModel(worker.Id, worker.Name, worker.Version, worker.LastHeartbeatAtUtc >= healthySince ? "Healthy" : "Unhealthy", worker.StartedAtUtc, worker.LastHeartbeatAtUtc, worker.LastActivityAtUtc, worker.LastActivity)).ToList();
    }

    public async Task<PagedResult<AdminJobModel>> GetJobsAsync(string? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = database.ReferenceRefreshJobs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(job => job.Status == status);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(job => job.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).Select(job => new AdminJobModel(job.Id, job.WorkerName, job.JobType, job.Provider, job.Status, job.Attempt, job.MaximumRetries, job.CreatedAtUtc, job.StartedAtUtc, job.CompletedAtUtc, job.ResultSummary, job.ErrorMessage)).ToListAsync(cancellationToken);
        return new(items, total, page, pageSize);
    }

    public async Task<PagedResult<AdminCountryModel>> GetCountriesAsync(string language, string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100); var now = timeProvider.GetUtcNow();
        var query = from country in database.Countries.AsNoTracking()
                    join guide in database.CountryTravelGuides.AsNoTracking() on country.Code equals guide.CountryCode into guides
                    from guide in guides.DefaultIfEmpty()
                    join city in database.Cities.AsNoTracking() on country.Code equals city.CountryCode into cities
                    select new { country, guide, CityCount = cities.Count() };
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var code = term.ToUpperInvariant();
            query = query.Where(row => row.country.Code == code || EF.Functions.ILike(row.country.EnglishName, $"%{term}%") || EF.Functions.ILike(row.country.ArabicName, $"%{term}%"));
        }
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderBy(row => row.country.EnglishName).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var items = rows.Select(row => new AdminCountryModel(row.country.Code, language == "ar" ? row.country.ArabicName : row.country.EnglishName, row.country.CurrencyCode, row.CityCount, row.guide?.UpdatedAtUtc, row.guide?.Source, row.guide is null ? "Missing" : row.guide.UpdatedAtUtc < now.AddDays(-90) ? "Outdated" : "Fresh")).ToList();
        return new(items, total, page, pageSize);
    }

    public Task<PlatformAnalyticsOverviewModel> GetAnalyticsOverviewAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken cancellationToken)
    {
        var period = NormalizePeriod(fromUtc, toUtc);
        return GetCachedAsync($"analytics:overview:{period.StartUtc:O}:{period.EndUtc:O}", async () =>
        {
            var activeToday = await CountActiveUsersAsync(period.EndUtc.AddDays(-1), period.EndUtc, cancellationToken);
            var activeWeek = await CountActiveUsersAsync(period.EndUtc.AddDays(-7), period.EndUtc, cancellationToken);
            var activeMonth = await CountActiveUsersAsync(period.EndUtc.AddDays(-30), period.EndUtc, cancellationToken);
            var previousDay = await CountActiveUsersAsync(period.PreviousEndUtc.AddDays(-1), period.PreviousEndUtc, cancellationToken);
            var previousWeek = await CountActiveUsersAsync(period.PreviousEndUtc.AddDays(-7), period.PreviousEndUtc, cancellationToken);
            var previousMonth = await CountActiveUsersAsync(period.PreviousEndUtc.AddDays(-30), period.PreviousEndUtc, cancellationToken);
            var users = await database.Users.CountAsync(cancellationToken);
            var tripCount = await database.Trips.CountAsync(cancellationToken);
            var stopCount = await database.Set<TripStop>().CountAsync(cancellationToken);
            var eventCount = await database.ActivityEvents.CountAsync(item => item.OccurredAtUtc >= period.StartUtc && item.OccurredAtUtc < period.EndUtc, cancellationToken);
            var trackingStartedAt = await database.ActivityEvents.OrderBy(item => item.OccurredAtUtc).Select(item => (DateTimeOffset?)item.OccurredAtUtc).FirstOrDefaultAsync(cancellationToken);
            var activeEvents = database.ActivityEvents.Where(item => item.OccurredAtUtc >= period.StartUtc && item.OccurredAtUtc < period.EndUtc);
            var activeUserIds = await activeEvents.Select(item => item.UserId).Distinct().ToListAsync(cancellationToken);
            var returningUsers = activeUserIds.Count == 0 ? 0 : await database.ActivityEvents
                .Where(item => activeUserIds.Contains(item.UserId) && item.OccurredAtUtc < period.StartUtc)
                .Select(item => item.UserId).Distinct().CountAsync(cancellationToken);
            var activeDayRows = await activeEvents.Select(item => new { item.UserId, item.OccurredAtUtc }).ToListAsync(cancellationToken);
            var activeDays = activeDayRows.GroupBy(item => item.UserId).Select(group => group.Select(item => item.OccurredAtUtc.UtcDateTime.Date).Distinct().Count()).ToList();
            return new PlatformAnalyticsOverviewModel(period, users,
                Compare(activeToday, previousDay), Compare(activeWeek, previousWeek), Compare(activeMonth, previousMonth),
                tripCount, new TripStatusAnalyticsModel(tripCount, 0, 0, 0, 0, tripCount),
                stopCount, tripCount == 0 ? 0 : Math.Round((decimal)stopCount / tripCount, 2),
                users == 0 ? 0 : Math.Round((decimal)tripCount / users, 2),
                activeDays.Count == 0 ? 0 : Math.Round((decimal)activeDays.Average(), 2),
                returningUsers, eventCount, trackingStartedAt);
        });
    }

    public Task<IReadOnlyList<AnalyticsTrendPointModel>> GetAnalyticsTrendsAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken cancellationToken)
    {
        var period = NormalizePeriod(fromUtc, toUtc);
        return GetCachedAsync($"analytics:trends:{period.StartUtc:O}:{period.EndUtc:O}", async () =>
        {
            var users = await database.Users.AsNoTracking().Where(item => item.CreatedAtUtc >= period.StartUtc && item.CreatedAtUtc < period.EndUtc).Select(item => item.CreatedAtUtc).ToListAsync(cancellationToken);
            var trips = await database.Trips.AsNoTracking().Where(item => item.CreatedAtUtc >= period.StartUtc && item.CreatedAtUtc < period.EndUtc).Select(item => item.CreatedAtUtc).ToListAsync(cancellationToken);
            var events = await database.ActivityEvents.AsNoTracking().Where(item => item.OccurredAtUtc >= period.StartUtc && item.OccurredAtUtc < period.EndUtc).Select(item => new { item.UserId, item.EventType, item.OccurredAtUtc }).ToListAsync(cancellationToken);
            var result = new List<AnalyticsTrendPointModel>();
            for (var date = DateOnly.FromDateTime(period.StartUtc.UtcDateTime.Date); date < DateOnly.FromDateTime(period.EndUtc.UtcDateTime.Date); date = date.AddDays(1))
            {
                var next = date.AddDays(1);
                result.Add(new(date,
                    users.Count(value => DateOnly.FromDateTime(value.UtcDateTime) == date),
                    events.Where(value => DateOnly.FromDateTime(value.OccurredAtUtc.UtcDateTime) == date).Select(value => value.UserId).Distinct().Count(),
                    trips.Count(value => DateOnly.FromDateTime(value.UtcDateTime) == date),
                    events.Count(value => value.EventType == "ItineraryGenerated" && DateOnly.FromDateTime(value.OccurredAtUtc.UtcDateTime) == date)));
            }
            return (IReadOnlyList<AnalyticsTrendPointModel>)result;
        });
    }

    public Task<IReadOnlyList<AnalyticsDestinationModel>> GetAnalyticsDestinationsAsync(string language, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, string? countryCode, int limit, CancellationToken cancellationToken)
    {
        var period = NormalizePeriod(fromUtc, toUtc); limit = Math.Clamp(limit, 1, 50);
        return GetCachedAsync($"analytics:destinations:{language}:{period.StartUtc:O}:{period.EndUtc:O}:{countryCode}:{limit}", async () =>
        {
            var query = from destination in database.TripDestinations.AsNoTracking()
                        join trip in database.Trips.AsNoTracking() on destination.TripId equals trip.Id
                        join country in database.Countries.AsNoTracking() on destination.CountryCode equals country.Code
                        where trip.CreatedAtUtc >= period.StartUtc && trip.CreatedAtUtc < period.EndUtc
                        select new { destination, country };
            if (!string.IsNullOrWhiteSpace(countryCode))
            {
                // Country codes are stored and supplied by the API as canonical uppercase ISO values.
                var normalizedCountryCode = countryCode.Trim();
                query = query.Where(item => item.destination.CountryCode == normalizedCountryCode);
            }
            var rows = await query.GroupBy(item => new { item.destination.CountryCode, item.destination.CityName, CountryName = language == "ar" ? item.country.ArabicName : item.country.EnglishName })
                .Select(group => new AnalyticsDestinationModel(group.Key.CountryCode, group.Key.CountryName, group.Key.CityName, group.Count()))
                .OrderByDescending(item => item.Trips).ThenBy(item => item.CountryName).Take(limit).ToListAsync(cancellationToken);
            return (IReadOnlyList<AnalyticsDestinationModel>)rows;
        });
    }

    public async Task<PagedResult<AnalyticsActivityModel>> GetAnalyticsActivityAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, string? eventType, int page, int pageSize, CancellationToken cancellationToken)
    {
        var period = NormalizePeriod(fromUtc, toUtc); page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = database.ActivityEvents.AsNoTracking().Where(item => item.OccurredAtUtc >= period.StartUtc && item.OccurredAtUtc < period.EndUtc);
        if (!string.IsNullOrWhiteSpace(eventType)) query = query.Where(item => item.EventType == eventType.Trim());
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(item => item.OccurredAtUtc).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(item => new AnalyticsActivityModel(item.Id, item.UserId, item.EventType, item.EntityType, item.EntityId, item.OccurredAtUtc)).ToListAsync(cancellationToken);
        return new(items, total, page, pageSize);
    }

    public Task<IReadOnlyList<AnalyticsPlaceModel>> GetAnalyticsPlacesAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int limit, CancellationToken cancellationToken)
    {
        var period = NormalizePeriod(fromUtc, toUtc); limit = Math.Clamp(limit, 1, 50);
        return GetCachedAsync($"analytics:places:{period.StartUtc:O}:{period.EndUtc:O}:{limit}", async () =>
        {
            var rows = await (from stop in database.Set<TripStop>().AsNoTracking()
                              join trip in database.Trips.AsNoTracking() on stop.TripId equals trip.Id
                              where trip.UpdatedAtUtc >= period.StartUtc && trip.UpdatedAtUtc < period.EndUtc
                              group stop by stop.Name into grouped
                              orderby grouped.Count() descending, grouped.Key
                              select new AnalyticsPlaceModel(grouped.Key, null, null, null, grouped.Count(), 0, 0, false)).Take(limit).ToListAsync(cancellationToken);
            return (IReadOnlyList<AnalyticsPlaceModel>)rows;
        });
    }

    private async Task<int> CountActiveUsersAsync(DateTimeOffset startUtc, DateTimeOffset endUtc, CancellationToken cancellationToken) =>
        await database.ActivityEvents.AsNoTracking().Where(item => item.OccurredAtUtc >= startUtc && item.OccurredAtUtc < endUtc).Select(item => item.UserId).Distinct().CountAsync(cancellationToken);

    private AnalyticsPeriodModel NormalizePeriod(DateTimeOffset? fromUtc, DateTimeOffset? toUtc)
    {
        var end = (toUtc ?? timeProvider.GetUtcNow()).ToUniversalTime();
        var start = (fromUtc ?? end.AddDays(-30)).ToUniversalTime();
        if (start >= end) start = end.AddDays(-1);
        if (end - start > TimeSpan.FromDays(366)) start = end.AddDays(-366);
        var days = Math.Max(1, (int)Math.Ceiling((end - start).TotalDays));
        return new(start, end, days, start.AddDays(-days), start);
    }

    private async Task<T> GetCachedAsync<T>(string key, Func<Task<T>> factory)
    {
        var value = await memoryCache.GetOrCreateAsync(key, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            return await factory();
        });
        return value!;
    }

    private static AnalyticsComparisonModel Compare(decimal current, decimal previous) => new(current, previous, previous == 0 ? (current == 0 ? 0 : 100) : Math.Round((current - previous) * 100 / previous, 1));
}

public sealed class WorkerTelemetry(AppDbContext database, TimeProvider timeProvider) : IWorkerTelemetry
{
    private static readonly string InstanceSuffix = $"{Environment.MachineName}-{Environment.ProcessId}";

    public async Task HeartbeatAsync(string workerName, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow(); var instanceId = $"{workerName}:{InstanceSuffix}";
        var instance = await database.WorkerInstances.SingleOrDefaultAsync(item => item.Id == instanceId, cancellationToken);
        if (instance is null) database.WorkerInstances.Add(new WorkerInstance(instanceId, workerName, "api-worker", now));
        else instance.Beat(now);
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> IsDueAsync(string workerName, TimeSpan interval, TimeSpan retryAfter, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var freshSince = now - interval; var retrySince = now - retryAfter;
        return !await database.ReferenceRefreshJobs.AsNoTracking().AnyAsync(job => job.WorkerName == workerName &&
            ((job.Status == ReferenceJobStatuses.Completed && job.CompletedAtUtc >= freshSince) || job.CreatedAtUtc >= retrySince), cancellationToken);
    }

    public async Task<Guid> StartJobAsync(string workerName, string jobType, string provider, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow(); var instanceId = $"{workerName}:{InstanceSuffix}";
        var instance = await database.WorkerInstances.SingleOrDefaultAsync(item => item.Id == instanceId, cancellationToken);
        if (instance is null) { instance = new WorkerInstance(instanceId, workerName, "api-worker", now); database.WorkerInstances.Add(instance); }
        else instance.Heartbeat(jobType, now);
        database.WorkerHeartbeats.Add(new WorkerHeartbeat(Guid.NewGuid(), instanceId, now, jobType));
        var job = new ReferenceRefreshJob(Guid.NewGuid(), workerName, jobType, provider, Guid.NewGuid().ToString("N"), now);
        database.ReferenceRefreshJobs.Add(job); await database.SaveChangesAsync(cancellationToken); return job.Id;
    }

    public async Task CompleteJobAsync(Guid jobId, string summary, CancellationToken cancellationToken)
    { var job = await database.ReferenceRefreshJobs.SingleOrDefaultAsync(item => item.Id == jobId, cancellationToken); if (job is null) return; job.Complete(summary, timeProvider.GetUtcNow()); await database.SaveChangesAsync(cancellationToken); }
    public async Task FailJobAsync(Guid jobId, Exception exception, CancellationToken cancellationToken)
    { var job = await database.ReferenceRefreshJobs.SingleOrDefaultAsync(item => item.Id == jobId, cancellationToken); if (job is null) return; job.Fail(exception.Message, timeProvider.GetUtcNow()); await database.SaveChangesAsync(cancellationToken); }
    public async Task SkipJobAsync(Guid jobId, string summary, CancellationToken cancellationToken)
    { var job = await database.ReferenceRefreshJobs.SingleOrDefaultAsync(item => item.Id == jobId, cancellationToken); if (job is null) return; job.Skip(summary, timeProvider.GetUtcNow()); await database.SaveChangesAsync(cancellationToken); }
}
