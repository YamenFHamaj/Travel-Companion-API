using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelCompanion.Application.Places;

namespace TravelCompanion.Api.Places;

[ApiController]
[Authorize]
[Route("api/v1/places")]
public sealed class PlacesController(IPlaceCatalog catalog) : ControllerBase
{
    /// <summary>Notable places around a city, read from the database and imported from Wikidata the first time.</summary>
    [HttpGet]
    [ProducesResponseType<CityPlacesModel>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CityPlacesModel>> ForCity([FromQuery] string? countryCode, [FromQuery] string? city, CancellationToken cancellationToken)
    {
        var code = countryCode?.Trim() ?? string.Empty;
        var name = city?.Trim() ?? string.Empty;
        if (code.Length != 2 || !code.All(char.IsAsciiLetter)) ModelState.AddModelError(nameof(countryCode), "Use a two-letter ISO country code.");
        if (name.Length is 0 or > 160) ModelState.AddModelError(nameof(city), "City name must be between 1 and 160 characters.");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var result = await catalog.GetForCityAsync(code, name, cancellationToken);
        return result.Status switch
        {
            CityPlacesStatus.Found => Ok(result.Places),
            CityPlacesStatus.CityNotFound => NotFound(),
            _ => Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Place data is temporarily unavailable.", detail: "The open place source could not be reached and no stored places exist for this city yet.")
        };
    }
}
