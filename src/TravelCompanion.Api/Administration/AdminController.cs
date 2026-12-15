using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelCompanion.Application.Administration;

namespace TravelCompanion.Api.Administration;

[ApiController]
[Authorize(Policy = "Admin")]
[Route("api/v1/admin")]
public sealed class AdminController(IAdminMonitoringService monitoring) : ControllerBase
{
    [HttpGet("dashboard/overview")] public Task<AdminOverviewModel> Overview(CancellationToken cancellationToken) => monitoring.GetOverviewAsync(cancellationToken);
    [HttpGet("workers")] public Task<IReadOnlyList<AdminWorkerModel>> Workers(CancellationToken cancellationToken) => monitoring.GetWorkersAsync(cancellationToken);
    [HttpGet("jobs")] public Task<PagedResult<AdminJobModel>> Jobs([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) => monitoring.GetJobsAsync(status, page, pageSize, cancellationToken);
    [HttpGet("countries")] public Task<PagedResult<AdminCountryModel>> Countries([FromQuery] string language = "en", [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) => monitoring.GetCountriesAsync(language is "ar" ? "ar" : "en", search, page, pageSize, cancellationToken);
    [HttpGet("analytics/overview")] public Task<PlatformAnalyticsOverviewModel> AnalyticsOverview([FromQuery] DateTimeOffset? fromUtc, [FromQuery] DateTimeOffset? toUtc, CancellationToken cancellationToken) => monitoring.GetAnalyticsOverviewAsync(fromUtc, toUtc, cancellationToken);
    [HttpGet("analytics/trends")] public Task<IReadOnlyList<AnalyticsTrendPointModel>> AnalyticsTrends([FromQuery] DateTimeOffset? fromUtc, [FromQuery] DateTimeOffset? toUtc, CancellationToken cancellationToken) => monitoring.GetAnalyticsTrendsAsync(fromUtc, toUtc, cancellationToken);
    [HttpGet("analytics/destinations")] public Task<IReadOnlyList<AnalyticsDestinationModel>> AnalyticsDestinations([FromQuery] string language = "en", [FromQuery] DateTimeOffset? fromUtc = null, [FromQuery] DateTimeOffset? toUtc = null, [FromQuery] string? countryCode = null, [FromQuery] int limit = 10, CancellationToken cancellationToken = default) => monitoring.GetAnalyticsDestinationsAsync(language is "ar" ? "ar" : "en", fromUtc, toUtc, countryCode, limit, cancellationToken);
    [HttpGet("analytics/activity")] public Task<PagedResult<AnalyticsActivityModel>> AnalyticsActivity([FromQuery] DateTimeOffset? fromUtc, [FromQuery] DateTimeOffset? toUtc, [FromQuery] string? eventType, [FromQuery] int page = 1, [FromQuery] int pageSize = 30, CancellationToken cancellationToken = default) => monitoring.GetAnalyticsActivityAsync(fromUtc, toUtc, eventType, page, pageSize, cancellationToken);
    [HttpGet("analytics/places")] public Task<IReadOnlyList<AnalyticsPlaceModel>> AnalyticsPlaces([FromQuery] DateTimeOffset? fromUtc, [FromQuery] DateTimeOffset? toUtc, [FromQuery] int limit = 10, CancellationToken cancellationToken = default) => monitoring.GetAnalyticsPlacesAsync(fromUtc, toUtc, limit, cancellationToken);
}
