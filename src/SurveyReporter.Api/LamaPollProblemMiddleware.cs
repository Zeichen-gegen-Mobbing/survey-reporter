using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.Logging;
using SurveyReporter.Core;

namespace SurveyReporter.Api;

/// <summary>Answers with a <see cref="LamaPollProblem"/> if an HTTP function can't read the responses from LamaPoll.</summary>
public sealed partial class LamaPollProblemMiddleware(ILogger<LamaPollProblemMiddleware> logger) : IFunctionsWorkerMiddleware
{
    public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        try
        {
            await next(context).ConfigureAwait(false);
        }
        catch (LamaPollException exception) when (context.GetHttpContext() is { } httpContext)
        {
            LogLamaPollFailed(logger, exception.Error, exception.Message, exception);
            var problem = new LamaPollProblem(exception.Error);
            httpContext.Response.StatusCode = problem.Status!.Value;
            await httpContext.Response
                .WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json", httpContext.RequestAborted)
                .ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The responses can't be read from LamaPoll ({Error}): {Reason}")]
    private static partial void LogLamaPollFailed(ILogger logger, LamaPollError error, string reason, Exception exception);
}
