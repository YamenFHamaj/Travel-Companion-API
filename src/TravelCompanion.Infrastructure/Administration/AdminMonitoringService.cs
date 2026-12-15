using Microsoft.EntityFrameworkCore;
using TravelCompanion.Application.Administration;
using TravelCompanion.Domain.Administration;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.Infrastructure.Administration;

public sealed class AdminMonitoringService(AppDbContext database, TimeProvider timeProvider) : IAdminMonitoringService
{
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
            await database.WorkerInstances.CountAsync(worker => worker.LastHeartbeatAtUtc >= now.AddMinutes(-5), cancellationToken),
            totalJobs == 0 ? 0 : Math.Round(successful * 100m / totalJobs, 1),
            durations.Count == 0 ? null : Math.Round(durations.Average(), 2));
    }

    public async Task<IReadOnlyList<AdminWorkerModel>> GetWorkersAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        return await database.WorkerInstances.AsNoTracking().OrderBy(worker => worker.Name).Select(worker => new AdminWorkerModel(worker.Id, worker.Name, worker.Version, worker.LastHeartbeatAtUtc >= now.AddMinutes(-5) ? "Healthy" : "Unhealthy", worker.StartedAtUtc, worker.LastHeartbeatAtUtc, worker.LastActivityAtUtc, worker.LastActivity)).ToListAsync(cancellationToken);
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
}

public sealed class WorkerTelemetry(AppDbContext database, TimeProvider timeProvider) : IWorkerTelemetry
{
    private static readonly string InstanceSuffix = $"{Environment.MachineName}-{Environment.ProcessId}";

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
