using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace SurveyReporter.Api;

public static class HealthFunction
{
    // Anonymous on purpose: the deploy smoke test and local readiness checks call it without a token.
    // It must never return data.
    /// <summary>Health check: answers 200 without a body.</summary>
    [Function("Health")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public static IActionResult Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "health")] HttpRequest request) =>
        new OkResult();
}
