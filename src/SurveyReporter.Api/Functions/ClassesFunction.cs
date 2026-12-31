using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using SurveyReporter.Api.Models;
using SurveyReporter.Core;
using SurveyReporter.Core.Bullying;
using SurveyReporter.Core.Reports;

namespace SurveyReporter.Api.Functions;

public sealed class ClassesFunction(ClassService classService, BullyingService bullyingService, ReportService reportService)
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
        var cancellationToken = request.HttpContext.RequestAborted;

        var results = new List<ClassResults>();
        foreach (var schoolClass in await classService.GetClassesAsync(cancellationToken))
        {
            results.Add(new ClassResults(
                schoolClass.School,
                schoolClass.Grade,
                schoolClass.Class,
                schoolClass.Responses,
                await bullyingService.EvaluateAsync(schoolClass, cancellationToken),
                await reportService.CreateReportAsync(schoolClass, cancellationToken)));
        }

        return new OkObjectResult(results);
    }
}
