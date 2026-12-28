using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using SurveyReporter.Core;

namespace SurveyReporter.Api.Functions;

public sealed class BullyingEvaluationFunction(SurveyService surveys, SurveyReader reader)
{
    /// <summary>
    /// The answers to the bullying questions of one class, only from participants who meet at least one bullying criterion.
    /// </summary>
    [Function("BullyingEvaluation")]
    [QueryParameter("school")]
    [QueryParameter("grade")]
    [QueryParameter("class")]
    [ProducesResponseType<BullyingEvaluation>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<LamaPollProblem>(StatusCodes.Status502BadGateway)]
    public Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "bullying-evaluation")] HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var query = request.Query;
        var schoolClass = new SchoolClass(query["school"].ToString(), query["grade"].ToString(), query["class"].ToString());
        return reader.ReadAsync(request, cancellationToken => surveys.GetBullyingEvaluationAsync(schoolClass, cancellationToken));
    }
}
