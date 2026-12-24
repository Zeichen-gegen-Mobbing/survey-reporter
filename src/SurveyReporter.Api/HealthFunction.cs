using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Options;
using SurveyReporter.Core;

namespace SurveyReporter.Api;

public sealed class HealthFunction(IOptions<LamaPollOptions> lamaPoll)
{
    public const string Name = "Health";

    // Anonymous on purpose: the deploy smoke test and local readiness checks call it without a token.
    // It only tells whether the LamaPoll API key is set. Never return or log the key or anything
    // derived from it (NFR-31, NFR-32).
    /// <summary>Health check: 200 if the API can read the LamaPoll API key, otherwise 500. No body.</summary>
    [AllowAnonymous]
    [Function(Name)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public IActionResult Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "health")] HttpRequest request) =>
        lamaPoll.Value.IsApiKeyConfigured
            ? new OkResult()
            : new StatusCodeResult(StatusCodes.Status500InternalServerError);
}
