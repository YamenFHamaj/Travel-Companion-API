using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelCompanion.Application.BorderRisk;
using TravelCompanion.Application.Profiles;

namespace TravelCompanion.Api.BorderRisk;

[ApiController]
[Authorize]
[Route("api/v1/countries/{countryCode:length(2)}/travel-requirements")]
public sealed class TravelRequirementsController(ITravelRequirementsProvider requirementsProvider, IProfileService profileService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<TravelRequirementLookup>> Get(string countryCode, [FromQuery] DateOnly? travelDate, CancellationToken cancellationToken)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var profile = await profileService.GetByUserIdAsync(userId, cancellationToken);
        if (profile is null || string.IsNullOrWhiteSpace(profile.NationalityCode))
            return BadRequest(new { message = "Create a profile with nationality before checking travel requirements." });

        return Ok(await requirementsProvider.GetEntryRequirementAsync(profile.NationalityCode, countryCode, travelDate ?? DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken));
    }
}
