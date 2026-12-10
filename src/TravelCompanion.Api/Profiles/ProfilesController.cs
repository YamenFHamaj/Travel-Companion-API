using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelCompanion.Application.Profiles;

namespace TravelCompanion.Api.Profiles;

[ApiController]
[Authorize]
[Route("api/v1/profiles")]
public sealed class ProfilesController(IProfileService profileService) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("options")]
    [ProducesResponseType<ProfileOptionsModel>(StatusCodes.Status200OK)]
    public ActionResult<ProfileOptionsModel> GetOptions() => Ok(profileService.GetOptions());

    [HttpPost]
    [ProducesResponseType<ProfileReadModel>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProfileReadModel>> Create(
        [FromBody] ProfileWriteModel model,
        CancellationToken cancellationToken)
    {
        var profile = await profileService.CreateAsync(model, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = profile.Id }, profile);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProfileReadModel>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProfileReadModel>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var profile = await profileService.GetByUserIdAsync(GetUserId(), cancellationToken);
        return profile is null || profile.Id != id ? NotFound() : Ok(profile);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<ProfileReadModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProfileReadModel>> Update(
        Guid id,
        [FromBody] ProfileWriteModel model,
        CancellationToken cancellationToken)
    {
        var ownedProfile = await profileService.GetByUserIdAsync(GetUserId(), cancellationToken);
        if (ownedProfile is null || ownedProfile.Id != id) return NotFound();
        var profile = await profileService.UpdateAsync(id, model, cancellationToken);
        return Ok(profile!);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var ownedProfile = await profileService.GetByUserIdAsync(GetUserId(), cancellationToken);
        return ownedProfile is null || ownedProfile.Id != id || !await profileService.DeleteAsync(id, cancellationToken) ? NotFound() : NoContent();
    }

    private Guid GetUserId() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
}
