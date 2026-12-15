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
}
