using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using SurveyReporter.Core;

namespace SurveyReporter.Api.Functions;

public sealed class ClassesFunction(SurveyService surveys)
{
    /// <summary>The results of all classes with finished responses in the current survey: the answers to the bullying questions and the report, which includes free text.</summary>
    [Function("Classes")]
    [ProducesResponseType<IReadOnlyList<ClassResults>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<SurveyProviderProblem>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "classes")] HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new OkObjectResult(await surveys.GetClassesAsync(request.HttpContext.RequestAborted));
    }
}
