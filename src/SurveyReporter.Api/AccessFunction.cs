using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace SurveyReporter.Api;

public static class AccessFunction
{
    // AuthorizationMiddleware rejects requests without a valid Social Visionary token before this runs.
    /// <summary>Checks that the signed-in user may use the app. 204 if so; no data.</summary>
    [Function("Access")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public static IActionResult Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "access")] HttpRequest request) =>
        new NoContentResult();
}
