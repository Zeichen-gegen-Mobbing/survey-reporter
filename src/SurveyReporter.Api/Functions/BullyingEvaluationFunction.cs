using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using SurveyReporter.Core;

namespace SurveyReporter.Api.Functions;

public sealed class BullyingEvaluationFunction(SurveyService surveys, SurveyReader reader)
{
    private static readonly JsonSerializerOptions _requestOptions = new(JsonSerializerOptions.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <summary>
    /// The answers to the bullying questions of one class, only from participants who meet at least one bullying criterion.
    /// </summary>
    /// <remarks>The class is in the body, because URLs end up in logs and in the browser history.</remarks>
    [Function("BullyingEvaluation")]
    [Consumes(typeof(SchoolClass), "application/json")]
    [ProducesResponseType<BullyingEvaluation>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<LamaPollProblem>(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "classes/answers")] HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        SchoolClass? schoolClass;
        try
        {
            schoolClass = await JsonSerializer.DeserializeAsync<SchoolClass>(
                request.Body, _requestOptions, request.HttpContext.RequestAborted).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            schoolClass = null;
        }

        return schoolClass is null
            ? new BadRequestResult()
            : await reader.ReadAsync(request, cancellationToken => surveys.GetBullyingEvaluationAsync(schoolClass, cancellationToken)).ConfigureAwait(false);
    }
}
