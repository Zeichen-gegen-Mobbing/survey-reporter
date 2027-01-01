using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.Logging;
using SurveyReporter.Api.Models;
using SurveyReporter.Core;

namespace SurveyReporter.Api;

/// <summary>Answers with a <see cref="SurveyProviderProblem"/> if an HTTP function can't read the survey from the survey provider.</summary>
public sealed partial class SurveyProviderProblemMiddleware(ILogger<SurveyProviderProblemMiddleware> logger) : IFunctionsWorkerMiddleware
{
    public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        try
        {
            await next(context);
        }
        catch (SurveyProviderException exception) when (context.GetHttpContext() is { } httpContext)
        {
            LogProviderFailed(logger, exception.Error, exception.Message, exception);
            var problem = new SurveyProviderProblem(exception.Error);
            httpContext.Response.StatusCode = problem.Status!.Value;
            await httpContext.Response
                .WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json", httpContext.RequestAborted);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The survey can't be read from the survey provider ({Error}): {Reason}")]
    private static partial void LogProviderFailed(ILogger logger, SurveyProviderError error, string reason, Exception exception);
}
