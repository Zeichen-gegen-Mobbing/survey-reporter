using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using SurveyReporter.Core;

namespace SurveyReporter.Api.Functions;

public sealed class ClassesFunction(SurveyService surveys)
{
    /// <summary>All schools and classes of the current survey with their number of finished responses.</summary>
    [Function("Classes")]
    [ProducesResponseType<IReadOnlyList<ClassResponses>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<LamaPollProblem>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "classes")] HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new OkObjectResult(await surveys.CountFinishedByClassAsync(request.HttpContext.RequestAborted).ConfigureAwait(false));
    }
}
