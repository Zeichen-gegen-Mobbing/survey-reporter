using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using SurveyReporter.Core;

namespace SurveyReporter.Api.Functions;

public sealed partial class ClassesFunction(SurveyService surveys, ILogger<ClassesFunction> logger)
{
    /// <summary>All schools and classes of the current survey with their number of finished responses and bullying situations.</summary>
    [Function("Classes")]
    [ProducesResponseType<IReadOnlyList<ClassResponses>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<LamaPollProblem>(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "classes")] HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Survey data must not be stored, not even in the browser's cache (NFR-21).
        request.HttpContext.Response.Headers.CacheControl = "no-store";
        try
        {
            return new OkObjectResult(await surveys.CountFinishedByClassAsync(request.HttpContext.RequestAborted).ConfigureAwait(false));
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
