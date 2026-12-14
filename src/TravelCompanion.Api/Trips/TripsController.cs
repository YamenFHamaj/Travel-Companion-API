using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelCompanion.Application.Trips;

namespace TravelCompanion.Api.Trips;

[ApiController]
[Authorize]
[Route("api/v1/trips")]
public sealed class TripsController(ITripService tripService) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<TripReadModel>> List(CancellationToken cancellationToken) => tripService.GetForUserAsync(GetUserId(), cancellationToken);

    [HttpGet("{tripId:guid}")]
    [ProducesResponseType<TripReadModel>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TripReadModel>> Get(Guid tripId, CancellationToken cancellationToken)
    {
        var trip = await tripService.GetByIdAsync(GetUserId(), tripId, cancellationToken);
        return trip is null ? NotFound() : Ok(trip);
    }

    [HttpPost]
    [ProducesResponseType<TripReadModel>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TripReadModel>> Create(TripWriteModel model, CancellationToken cancellationToken)
    {
        var trip = await tripService.CreateAsync(GetUserId(), model, cancellationToken);
        return CreatedAtAction(nameof(List), trip);
    }

    [HttpDelete("{tripId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid tripId, CancellationToken cancellationToken)
        => await tripService.DeleteAsync(GetUserId(), tripId, cancellationToken) ? NoContent() : NotFound();

    private Guid GetUserId() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
}
