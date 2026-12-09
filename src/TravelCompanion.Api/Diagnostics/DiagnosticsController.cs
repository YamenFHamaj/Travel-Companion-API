using Microsoft.AspNetCore.Mvc;

namespace TravelCompanion.Api.Diagnostics;

[ApiController]
[Route("api/v1/diagnostics")]
public sealed class DiagnosticsController : ControllerBase
{
    [HttpPost("validation-probe")]
    [ProducesResponseType(typeof(ValidationProbeRequest), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public ActionResult<ValidationProbeRequest> Validate(ValidationProbeRequest request) => Ok(request);
}
