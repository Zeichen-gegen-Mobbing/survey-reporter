using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace SurveyReporter.Api.Functions;

public static class AccessFunction
{
    // Of little use on its own: it only lets the frontend check access right after sign-in, and the tests use it as
    // the only protected endpoint. Remove it once real endpoints exist and the frontend can use their 403 instead.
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
