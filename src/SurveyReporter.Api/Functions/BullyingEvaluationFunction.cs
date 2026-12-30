using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using SurveyReporter.Core;

namespace SurveyReporter.Api.Functions;

public sealed class BullyingEvaluationFunction(SurveyService surveys)
{
    /// <summary>
    /// The answers to the bullying questions of one class, only from participants who meet at least one bullying criterion.
    /// </summary>
    [Function("BullyingEvaluation")]
    [ProducesResponseType<BullyingEvaluation>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<LamaPollProblem>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "bullying-evaluation")] HttpRequest request,
        SchoolClass query) // The worker binds the query string only to a parameter named "query".
    {
        ArgumentNullException.ThrowIfNull(request);
        return new OkObjectResult(await surveys.GetBullyingEvaluationAsync(query, request.HttpContext.RequestAborted).ConfigureAwait(false));
    }
}
