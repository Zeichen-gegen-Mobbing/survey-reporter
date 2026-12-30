using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using SurveyReporter.Core;

namespace SurveyReporter.Api.Functions;

public sealed class ReportFunction(SurveyService surveys)
{
    /// <summary>The survey results of one class for its report, with the anonymity rules applied. Includes free text.</summary>
    [Function("Report")]
    [ProducesResponseType<ClassReport>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<LamaPollProblem>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "report")] HttpRequest request,
        SchoolClass query)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new OkObjectResult(await surveys.GetReportAsync(query, request.HttpContext.RequestAborted));
    }
}
