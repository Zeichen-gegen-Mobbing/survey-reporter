using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using SurveyReporter.Core;

namespace SurveyReporter.Api;

/// <summary>Turns survey data, or why LamaPoll gave none, into the response of a function.</summary>
public sealed partial class SurveyReader(ILogger<SurveyReader> logger)
{
    public async Task<IActionResult> ReadAsync<T>(HttpRequest request, Func<CancellationToken, Task<T>> read)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(read);

        // Survey data must not be stored, not even in the browser's cache (NFR-21).
        request.HttpContext.Response.Headers.CacheControl = "no-store";
        try
        {
            return new OkObjectResult(await read(request.HttpContext.RequestAborted).ConfigureAwait(false));
        }
        catch (LamaPollException exception)
        {
            LogLamaPollFailed(logger, exception.Error, exception.Message, exception);
            return new ObjectResult(new LamaPollProblem(exception.Error));
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The responses can't be read from LamaPoll ({Error}): {Reason}")]
    private static partial void LogLamaPollFailed(ILogger logger, LamaPollError error, string reason, Exception exception);
}

/// <summary>Why the API got no usable answer from LamaPoll.</summary>
public sealed class LamaPollProblem : ProblemDetails
{
    public LamaPollProblem(LamaPollError error)
    {
        Title = "The survey data can't be read from LamaPoll.";
        Status = StatusCodes.Status502BadGateway;
        Error = error;
    }

    public LamaPollError Error { get; }
}
