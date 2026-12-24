using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;

namespace SurveyReporter.Api;

/// <summary>
/// Runs <see cref="ApiAuthentication.AuthorizeAsync"/> before every HTTP function except the anonymous ones,
/// so a new function is protected without extra code (NFR-34).
/// </summary>
internal sealed class AuthorizationMiddleware : IFunctionsWorkerMiddleware
{
    public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
    {
        var httpContext = context.GetHttpContext();
        if (httpContext is not null && !ApiAuthentication.IsAnonymous(context.FunctionDefinition.Name))
        {
            var status = await ApiAuthentication.AuthorizeAsync(httpContext).ConfigureAwait(false);
            if (status is not null)
            {
                httpContext.Response.StatusCode = status.Value;
                return;
            }
        }

        await next(context).ConfigureAwait(false);
    }
}
