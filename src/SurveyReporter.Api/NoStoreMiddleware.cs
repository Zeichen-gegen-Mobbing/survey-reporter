using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;

namespace SurveyReporter.Api;

/// <summary>Forbids storing the response of any HTTP function, even in the browser's cache (NFR-21).</summary>
public sealed class NoStoreMiddleware : IFunctionsWorkerMiddleware
{
    public Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        if (context.GetHttpContext() is { } httpContext)
        {
            httpContext.Response.Headers.CacheControl = "no-store";
        }

        return next(context);
    }
}
