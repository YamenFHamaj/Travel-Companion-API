namespace TravelCompanion.Application.Administration;

public sealed record AdminOverviewModel(int TotalCountries, int CountriesWithGuide, int OutdatedGuides, int TotalJobsToday, int SuccessfulJobsToday, int FailedJobsToday, int ActiveWorkers, decimal SuccessRate, double? AverageJobDurationSeconds);
public sealed record AdminWorkerModel(string Id, string Name, string Version, string Status, DateTimeOffset StartedAtUtc, DateTimeOffset LastHeartbeatAtUtc, DateTimeOffset LastActivityAtUtc, string? LastActivity);
public sealed record AdminJobModel(Guid Id, string WorkerName, string JobType, string Provider, string Status, int Attempt, int MaximumRetries, DateTimeOffset CreatedAtUtc, DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc, string? ResultSummary, string? ErrorMessage);
public sealed record AdminCountryModel(string Code, string Name, string CurrencyCode, int CityCount, DateTimeOffset? GuideUpdatedAtUtc, string? GuideSource, string Freshness);
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public interface IAdminMonitoringService
{
    Task<AdminOverviewModel> GetOverviewAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AdminWorkerModel>> GetWorkersAsync(CancellationToken cancellationToken);
    Task<PagedResult<AdminJobModel>> GetJobsAsync(string? status, int page, int pageSize, CancellationToken cancellationToken);
    Task<PagedResult<AdminCountryModel>> GetCountriesAsync(string language, string? search, int page, int pageSize, CancellationToken cancellationToken);
}

public interface IWorkerTelemetry
{
    Task<Guid> StartJobAsync(string workerName, string jobType, string provider, CancellationToken cancellationToken);
    Task CompleteJobAsync(Guid jobId, string summary, CancellationToken cancellationToken);
    Task FailJobAsync(Guid jobId, Exception exception, CancellationToken cancellationToken);
    Task SkipJobAsync(Guid jobId, string summary, CancellationToken cancellationToken);
}
