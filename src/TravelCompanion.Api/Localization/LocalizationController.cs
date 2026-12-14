using Microsoft.AspNetCore.Mvc;
using TravelCompanion.Application.Localization;

namespace TravelCompanion.Api.Localization;

[ApiController]
[Route("api/v1/localization")]
public sealed class LocalizationController(ILocalizationService localizationService) : ControllerBase
{
    [HttpGet("languages")]
    public async Task<ActionResult<IReadOnlyCollection<LocalizationLanguageModel>>> GetLanguages(CancellationToken cancellationToken) =>
        Ok(await localizationService.GetLanguagesAsync(cancellationToken));

    [HttpGet("{languageCode}/version")]
    public async Task<ActionResult<LocalizationVersionModel>> GetVersion(string languageCode, CancellationToken cancellationToken)
    {
        var version = await localizationService.GetPublishedVersionAsync(languageCode, cancellationToken);
        return version is null ? NotFound() : Ok(version);
    }

    [HttpGet("{languageCode}")]
    public async Task<IActionResult> GetBundle(string languageCode, CancellationToken cancellationToken)
    {
        var bundle = await localizationService.GetPublishedBundleAsync(languageCode, cancellationToken);
        if (bundle is null) return NotFound();
        var etag = $"\"{bundle.LanguageCode}-{bundle.Version}\"";
        if (Request.Headers.IfNoneMatch.Any(value => string.Equals(value, etag, StringComparison.Ordinal))) return StatusCode(StatusCodes.Status304NotModified);
        Response.Headers.ETag = etag;
        Response.Headers.CacheControl = "public, max-age=300, stale-while-revalidate=86400";
        return Content($"{{\"languageCode\":\"{bundle.LanguageCode}\",\"version\":{bundle.Version},\"direction\":\"{bundle.Direction}\",\"publishedAt\":\"{bundle.PublishedAt:O}\",\"translations\":{bundle.BundleJson}}}", "application/json");
    }
}
