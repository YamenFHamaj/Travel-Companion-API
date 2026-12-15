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

    [HttpPut("{tripId:guid}")]
    [ProducesResponseType<TripReadModel>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TripReadModel>> Update(Guid tripId, TripWriteModel model, CancellationToken cancellationToken)
        => await tripService.UpdateAsync(GetUserId(), tripId, model, cancellationToken) is { } trip ? Ok(trip) : NotFound();

    [HttpGet("{tripId:guid}/itinerary")]
    [ProducesResponseType<TripItineraryModel>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TripItineraryModel>> GetItinerary(Guid tripId, CancellationToken cancellationToken)
        => await tripService.GetItineraryAsync(GetUserId(), tripId, cancellationToken) is { } itinerary ? Ok(itinerary) : NotFound();

    /// <summary>Replaces every day and stop of the trip. Send the version you last read; a stale version returns 409 with the current version.</summary>
    [HttpPut("{tripId:guid}/itinerary")]
    [ProducesResponseType<TripItineraryModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TripItineraryModel>> ReplaceItinerary(Guid tripId, TripItineraryWriteModel model, CancellationToken cancellationToken)
    {
        var result = await tripService.ReplaceItineraryAsync(GetUserId(), tripId, model, cancellationToken);
        switch (result.Status)
        {
            case TripItineraryUpdateStatus.Updated:
                return Ok(result.Itinerary);
            case TripItineraryUpdateStatus.NotFound:
                return NotFound();
            case TripItineraryUpdateStatus.DayOutOfRange:
                ModelState.AddModelError(nameof(TripItineraryWriteModel.Days), "Every day index must be lower than the trip's number of days.");
                return ValidationProblem(ModelState);
            default:
                var conflict = ProblemDetailsFactory.CreateProblemDetails(HttpContext, StatusCodes.Status409Conflict,
                    "The itinerary was changed by another request.", detail: "Reload the itinerary, or resend with expectedVersion set to currentVersion to overwrite it.");
                conflict.Extensions["currentVersion"] = result.CurrentVersion;
                return Conflict(conflict);
        }
    }

    [HttpDelete("{tripId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid tripId, CancellationToken cancellationToken)
        => await tripService.DeleteAsync(GetUserId(), tripId, cancellationToken) ? NoContent() : NotFound();

    private Guid GetUserId() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
}
