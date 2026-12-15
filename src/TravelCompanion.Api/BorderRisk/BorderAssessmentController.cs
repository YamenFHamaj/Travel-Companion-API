using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelCompanion.Application.BorderRisk;

namespace TravelCompanion.Api.BorderRisk;

[ApiController]
[Authorize]
[Route("api/v1/trips/{tripId:guid}/border-assessment")]
public sealed class BorderAssessmentController(IRouteRiskAssessmentService assessmentService) : ControllerBase
{
    [HttpGet] public async Task<ActionResult<RouteBorderAssessmentResult>> Get(Guid tripId, CancellationToken cancellationToken) => (await assessmentService.GetAsync(GetUserId(), tripId, cancellationToken)) is { } result ? Ok(result) : NotFound();
    [HttpGet("/api/v1/trips/{tripId:guid}/border-alerts")] public async Task<ActionResult<IReadOnlyList<RouteAlertModel>>> Alerts(Guid tripId, CancellationToken cancellationToken) =>
        (await assessmentService.GetAsync(GetUserId(), tripId, cancellationToken)) is { } result ? Ok(result.Alerts) : NotFound();
    [HttpPost("refresh")] public async Task<ActionResult<RouteBorderAssessmentResult>> Refresh(Guid tripId, CancellationToken cancellationToken) => (await assessmentService.RefreshAsync(GetUserId(), tripId, cancellationToken)) is { } result ? Ok(result) : NotFound();
    [HttpPost] public async Task<ActionResult<RouteBorderAssessmentResult>> Assess(Guid tripId, CancellationToken cancellationToken) => (await assessmentService.RefreshAsync(GetUserId(), tripId, cancellationToken)) is { } result ? Ok(result) : NotFound();
    private Guid GetUserId() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
}
