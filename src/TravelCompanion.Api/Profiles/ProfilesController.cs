using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using TravelCompanion.Application.Profiles;

namespace TravelCompanion.Api.Profiles;

[ApiController]
[Route("api/v1/profiles")]
public sealed class ProfilesController(IProfileService profileService) : ControllerBase
{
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
        var profile = await profileService.GetAsync(id, cancellationToken);
        return profile is null ? NotFound() : Ok(profile);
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
        var profile = await profileService.UpdateAsync(id, model, cancellationToken);
        return profile is null ? NotFound() : Ok(profile);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        await profileService.DeleteAsync(id, cancellationToken) ? NoContent() : NotFound();
}
