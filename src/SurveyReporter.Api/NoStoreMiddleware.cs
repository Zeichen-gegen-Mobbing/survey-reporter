using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;

namespace SurveyReporter.Api;

/// <summary>Sets CacheControl to no-store to prevent caching (NFR-21).</summary>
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
