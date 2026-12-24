using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using SurveyReporter.Core;

namespace SurveyReporter.Api.Functions;

public sealed partial class ClassesFunction(LamaPollClient lamaPoll, ILogger<ClassesFunction> logger)
{
    /// <summary>All schools and classes of the current survey with their number of finished responses and bullying situations.</summary>
    [Function("Classes")]
    [ProducesResponseType<ClassList>(StatusCodes.Status200OK)]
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
            var responses = await lamaPoll.GetResponsesAsync(
                FinishedResponses.Columns, BullyingCriteria.Variables, request.HttpContext.RequestAborted).ConfigureAwait(false);
            return new OkObjectResult(new ClassList(
                FinishedResponses.CountByClass(responses), BullyingCriteria.MissingVariables(responses), BullyingCount.MinimumResponses));
        }
        catch (LamaPollException exception)
        {
            LogLamaPollFailed(logger, exception.Error, exception);
            return new ObjectResult(new LamaPollProblem(exception.Error)) { StatusCode = StatusCodes.Status502BadGateway };
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The responses can't be read from LamaPoll: {Error}")]
    private static partial void LogLamaPollFailed(ILogger logger, LamaPollError error, Exception exception);
}

/// <param name="Classes">The classes with finished responses.</param>
/// <param name="MissingBullyingVariables">
/// Survey variables that the bullying count needs, but LamaPoll doesn't have. If there are any, no class has a count.
/// </param>
/// <param name="MinimumBullyingResponses">Classes with fewer finished responses have no bullying count.</param>
public sealed record ClassList(
    IReadOnlyList<ClassResponses> Classes, IReadOnlyList<string> MissingBullyingVariables, int MinimumBullyingResponses);

/// <summary>Why the API got no usable answer from LamaPoll.</summary>
public sealed record LamaPollProblem(LamaPollError Error);
