using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SurveyReporter.Core;

namespace SurveyReporter.Api;

public static class LamaPollServiceCollectionExtensions
{
    /// <summary>The survey service with its LamaPoll client, settings and health check (part of /api/health).</summary>
    public static IServiceCollection AddLamaPoll(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LamaPollOptions>().Bind(configuration.GetSection(LamaPollOptions.SectionName)).ValidateDataAnnotations();
        services.AddHttpClient<LamaPollClient, LamaPollClient>(
            (http, provider) => new LamaPollClient(http, provider.GetRequiredService<IOptions<LamaPollOptions>>().Value));
        services.AddTransient<SurveyService>();
        services.AddHealthChecks().AddCheck<LamaPollHealthCheck>("lamapoll");
        return services;
    }
}

/// <summary>The LamaPoll settings are valid, and LamaPoll answers, accepts the API key and has the survey.</summary>
internal sealed partial class LamaPollHealthCheck(IServiceProvider services, ILogger<LamaPollHealthCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            // Not injected, because creating the client already fails if the settings are invalid.
            await services.GetRequiredService<SurveyService>().CheckAsync(cancellationToken).ConfigureAwait(false);
            return HealthCheckResult.Healthy();
        }
        catch (OptionsValidationException exception)
        {
            // The validation messages are fixed texts and never contain the key.
            LogInvalidSettings(logger, string.Join("; ", exception.Failures));
            return HealthCheckResult.Unhealthy();
        }
        catch (LamaPollException exception)
        {
            LogNotUsable(logger, exception.Error, exception);
            return HealthCheckResult.Unhealthy();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The LamaPoll settings are invalid: {Failures}")]
    private static partial void LogInvalidSettings(ILogger logger, string failures);

    [LoggerMessage(Level = LogLevel.Warning, Message = "LamaPoll can't be used: {Error}")]
    private static partial void LogNotUsable(ILogger logger, LamaPollError error, Exception exception);
}
