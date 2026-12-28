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
    /// <remarks>A path segment can't be empty, so <c>_</c> stands for an empty school, grade or class.</remarks>
    [Function("BullyingEvaluation")]
    [ProducesResponseType<BullyingEvaluation>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<LamaPollProblem>(StatusCodes.Status502BadGateway)]
    public Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "schools/{school}/grades/{grade}/classes/{class}/answers")] HttpRequest request,
        string school,
        string grade,
        string @class)
    {
        var schoolClass = new SchoolClass(Key(school), Key(grade), Key(@class));
        return reader.ReadAsync(request, cancellationToken => surveys.GetBullyingEvaluationAsync(schoolClass, cancellationToken));
    }

    /// <summary>The Functions host decodes every character of a path segment except the slash.</summary>
    private static string Key(string segment) =>
        segment == "_" ? "" : segment.Replace("%2F", "/", StringComparison.OrdinalIgnoreCase);
}
