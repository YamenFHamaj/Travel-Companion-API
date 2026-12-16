using Microsoft.AspNetCore.Mvc;
using TravelCompanion.Application.ReferenceData;

namespace TravelCompanion.Api.ReferenceData;

[ApiController]
[Route("api/v1/reference")]
public sealed class ReferenceDataController(IReferenceDataService referenceData, ITravelAdvisoryService travelAdvisories) : ControllerBase
{
    [HttpGet("countries")]
    public Task<IReadOnlyList<CountryModel>> Countries([FromQuery] string language = "ar", CancellationToken cancellationToken = default) => referenceData.GetCountriesAsync(language, cancellationToken);

    [HttpGet("countries/{countryCode}/cities")]
    public Task<IReadOnlyList<CityModel>> Cities(string countryCode, [FromQuery] string language = "ar", CancellationToken cancellationToken = default) => referenceData.GetCitiesAsync(countryCode, language, cancellationToken);

    /// <summary>Official FCDO travel advice for a country (English text; the level and section names are codes for the UI to translate).</summary>
    [HttpGet("countries/{countryCode}/advisory")]
    [ProducesResponseType<TravelAdvisoryModel>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TravelAdvisoryModel>> Advisory(string countryCode, CancellationToken cancellationToken)
    {
        if (countryCode.Length != 2 || !countryCode.All(char.IsAsciiLetter)) return NotFound();
        var advisory = await travelAdvisories.GetAsync(countryCode, cancellationToken);
        return advisory is null ? NotFound() : Ok(advisory);
    }

    [HttpGet("currencies")]
    public Task<IReadOnlyList<CurrencyRateModel>> Currencies([FromQuery] string language = "ar", CancellationToken cancellationToken = default) => referenceData.GetCurrenciesAsync(language, cancellationToken);

    [HttpGet("travel-guides")]
    public Task<IReadOnlyList<CountryTravelGuideModel>> TravelGuides([FromQuery] string countryCodes, [FromQuery] string nationalityCode, [FromQuery] string language = "ar", CancellationToken cancellationToken = default)
        => referenceData.GetTravelGuidesAsync((countryCodes ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), nationalityCode ?? string.Empty, language, cancellationToken);
}
