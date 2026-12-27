using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using SurveyReporter.Core;

namespace SurveyReporter.Api.Functions;

public sealed partial class ClassesFunction(SurveyService surveys, ILogger<ClassesFunction> logger)
{
    private static readonly JsonSerializerOptions _requestOptions = new(JsonSerializerOptions.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <summary>All schools and classes of the current survey with their number of finished responses.</summary>
    [Function("Classes")]
    [ProducesResponseType<IReadOnlyList<ClassResponses>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<LamaPollProblem>(StatusCodes.Status502BadGateway)]
    public Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "classes")] HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ReadSurveyAsync(request, surveys.CountFinishedByClassAsync);
    }

    /// <summary>
    /// The answers to the bullying questions of one class, only from participants who meet at least one bullying criterion.
    /// </summary>
    /// <remarks>The class is in the body, because URLs end up in logs and in the browser history.</remarks>
    [Function("ClassAnswers")]
    [Consumes(typeof(SchoolClass), "application/json")]
    [ProducesResponseType<ClassAnswers>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<LamaPollProblem>(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> GetAnswers(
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
            : await ReadSurveyAsync(request, cancellationToken => surveys.GetAnswersAsync(schoolClass, cancellationToken)).ConfigureAwait(false);
    }

    private async Task<IActionResult> ReadSurveyAsync<T>(HttpRequest request, Func<CancellationToken, Task<T>> read)
    {
        // Survey data must not be stored, not even in the browser's cache (NFR-21).
        request.HttpContext.Response.Headers.CacheControl = "no-store";
        try
        {
            return new OkObjectResult(await read(request.HttpContext.RequestAborted).ConfigureAwait(false));
        }
        catch (LamaPollException exception)
        {
            LogLamaPollFailed(logger, exception.Error, exception.Message, exception);
            return new ObjectResult(new LamaPollProblem(exception.Error)) { StatusCode = StatusCodes.Status502BadGateway };
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The responses can't be read from LamaPoll ({Error}): {Reason}")]
    private static partial void LogLamaPollFailed(ILogger logger, LamaPollError error, string reason, Exception exception);
}

/// <summary>Why the API got no usable answer from LamaPoll.</summary>
public sealed record LamaPollProblem(LamaPollError Error);
