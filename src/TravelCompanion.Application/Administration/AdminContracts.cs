namespace TravelCompanion.Application.Administration;

public sealed record AdminOverviewModel(int TotalCountries, int CountriesWithGuide, int OutdatedGuides, int TotalJobsToday, int SuccessfulJobsToday, int FailedJobsToday, int ActiveWorkers, decimal SuccessRate, double? AverageJobDurationSeconds);
public sealed record AdminWorkerModel(string Id, string Name, string Version, string Status, DateTimeOffset StartedAtUtc, DateTimeOffset LastHeartbeatAtUtc, DateTimeOffset LastActivityAtUtc, string? LastActivity);
public sealed record AdminJobModel(Guid Id, string WorkerName, string JobType, string Provider, string Status, int Attempt, int MaximumRetries, DateTimeOffset CreatedAtUtc, DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc, string? ResultSummary, string? ErrorMessage);
public sealed record AdminCountryModel(string Code, string Name, string CurrencyCode, int CityCount, DateTimeOffset? GuideUpdatedAtUtc, string? GuideSource, string Freshness);
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public sealed record AnalyticsPeriodModel(DateTimeOffset StartUtc, DateTimeOffset EndUtc, int Days, DateTimeOffset PreviousStartUtc, DateTimeOffset PreviousEndUtc);
public sealed record AnalyticsComparisonModel(decimal Value, decimal PreviousValue, decimal ChangePercent);
public sealed record TripStatusAnalyticsModel(int Total, int Published, int Draft, int Completed, int Cancelled, int Unclassified);
public sealed record PlatformAnalyticsOverviewModel(
    AnalyticsPeriodModel Period,
    int RegisteredUsers,
    AnalyticsComparisonModel DailyActiveUsers,
    AnalyticsComparisonModel WeeklyActiveUsers,
    AnalyticsComparisonModel MonthlyActiveUsers,
    int TotalTrips,
    TripStatusAnalyticsModel TripStatus,
    int ItineraryStops,
    decimal AverageStopsPerTrip,
    decimal AverageTripsPerUser,
    decimal AverageActiveDaysPerUser,
    int ReturningUsers,
    int TrackedEvents,
    DateTimeOffset? TrackingStartedAtUtc);
public sealed record AnalyticsTrendPointModel(DateOnly Date, int RegisteredUsers, int ActiveUsers, int TripsCreated, int ItinerariesGenerated);
public sealed record AnalyticsDestinationModel(string CountryCode, string CountryName, string? CityName, int Trips);
public sealed record AnalyticsActivityModel(Guid Id, Guid UserId, string EventType, string? EntityType, string? EntityId, DateTimeOffset OccurredAtUtc);
public sealed record AnalyticsPlaceModel(string Name, string? City, string? CountryCode, string? Category, int AddedToItinerary, int Saved, int Visited, bool VisitTrackingAvailable);

public interface IAdminMonitoringService
{
    Task<AdminOverviewModel> GetOverviewAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AdminWorkerModel>> GetWorkersAsync(CancellationToken cancellationToken);
    Task<PagedResult<AdminJobModel>> GetJobsAsync(string? status, int page, int pageSize, CancellationToken cancellationToken);
    Task<PagedResult<AdminCountryModel>> GetCountriesAsync(string language, string? search, int page, int pageSize, CancellationToken cancellationToken);
    Task<PlatformAnalyticsOverviewModel> GetAnalyticsOverviewAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken cancellationToken);
    Task<IReadOnlyList<AnalyticsTrendPointModel>> GetAnalyticsTrendsAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken cancellationToken);
    Task<IReadOnlyList<AnalyticsDestinationModel>> GetAnalyticsDestinationsAsync(string language, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, string? countryCode, int limit, CancellationToken cancellationToken);
    Task<PagedResult<AnalyticsActivityModel>> GetAnalyticsActivityAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, string? eventType, int page, int pageSize, CancellationToken cancellationToken);
    Task<IReadOnlyList<AnalyticsPlaceModel>> GetAnalyticsPlacesAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int limit, CancellationToken cancellationToken);
}

public interface IWorkerTelemetry
{
    Task<Guid> StartJobAsync(string workerName, string jobType, string provider, CancellationToken cancellationToken);
    Task CompleteJobAsync(Guid jobId, string summary, CancellationToken cancellationToken);
    Task FailJobAsync(Guid jobId, Exception exception, CancellationToken cancellationToken);
    Task SkipJobAsync(Guid jobId, string summary, CancellationToken cancellationToken);
    /// <summary>Records that the worker process is alive without starting a job.</summary>
    Task HeartbeatAsync(string workerName, CancellationToken cancellationToken);
    /// <summary>
    /// True when the worker has no completed job within <paramref name="interval"/> and no job started within
    /// <paramref name="retryAfter"/>, so a restart does not re-download data that is still fresh and a failing source is not hammered.
    /// </summary>
    Task<bool> IsDueAsync(string workerName, TimeSpan interval, TimeSpan retryAfter, CancellationToken cancellationToken);
}
