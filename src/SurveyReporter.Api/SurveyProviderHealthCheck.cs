using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SurveyReporter.Core;

namespace SurveyReporter.Api;

/// <summary>The survey provider's settings are valid, and it answers, accepts the API key and has the survey.</summary>
internal sealed partial class SurveyProviderHealthCheck(IServiceProvider services, ILogger<SurveyProviderHealthCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await services.GetRequiredService<SurveyService>().CheckHealthAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (OptionsValidationException exception)
        {
            // The validation messages are fixed texts and never contain the key.
            LogInvalidSettings(logger, string.Join("; ", exception.Failures));
            return HealthCheckResult.Unhealthy();
        }
        catch (SurveyProviderException exception)
        {
            LogNotUsable(logger, exception.Error, exception.Message, exception);
            return HealthCheckResult.Unhealthy();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The survey provider's settings are invalid: {Failures}")]
    private static partial void LogInvalidSettings(ILogger logger, string failures);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The survey provider can't be used ({Error}): {Reason}")]
    private static partial void LogNotUsable(ILogger logger, SurveyProviderError error, string reason, Exception exception);
}
