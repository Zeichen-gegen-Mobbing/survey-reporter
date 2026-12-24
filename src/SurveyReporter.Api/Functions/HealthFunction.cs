using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SurveyReporter.Api.Functions;

public sealed class HealthFunction(HealthCheckService health)
{
    public const string Name = "Health";

    /// <summary>Health check: 200 if the API is healthy, otherwise 500. No body.</summary>
    [AllowAnonymous]
    [Function(Name)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "health")] HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var report = await health.CheckHealthAsync(request.HttpContext.RequestAborted).ConfigureAwait(false);
        return report.Status == HealthStatus.Healthy
            ? new OkResult()
            : new StatusCodeResult(StatusCodes.Status500InternalServerError);
    }
}
