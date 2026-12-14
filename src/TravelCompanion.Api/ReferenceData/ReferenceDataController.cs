using Microsoft.AspNetCore.Mvc;
using TravelCompanion.Application.ReferenceData;

namespace TravelCompanion.Api.ReferenceData;

[ApiController]
[Route("api/v1/reference")]
public sealed class ReferenceDataController(IReferenceDataService referenceData) : ControllerBase
{
    [HttpGet("countries")]
    public Task<IReadOnlyList<CountryModel>> Countries([FromQuery] string language = "ar", CancellationToken cancellationToken = default) => referenceData.GetCountriesAsync(language, cancellationToken);

    [HttpGet("countries/{countryCode}/cities")]
    public Task<IReadOnlyList<CityModel>> Cities(string countryCode, [FromQuery] string language = "ar", CancellationToken cancellationToken = default) => referenceData.GetCitiesAsync(countryCode, language, cancellationToken);

    [HttpGet("currencies")]
    public Task<IReadOnlyList<CurrencyRateModel>> Currencies([FromQuery] string language = "ar", CancellationToken cancellationToken = default) => referenceData.GetCurrenciesAsync(language, cancellationToken);

    [HttpGet("travel-guides")]
    public Task<IReadOnlyList<CountryTravelGuideModel>> TravelGuides([FromQuery] string countryCodes, [FromQuery] string nationalityCode, [FromQuery] string language = "ar", CancellationToken cancellationToken = default)
        => referenceData.GetTravelGuidesAsync((countryCodes ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), nationalityCode ?? string.Empty, language, cancellationToken);
}
