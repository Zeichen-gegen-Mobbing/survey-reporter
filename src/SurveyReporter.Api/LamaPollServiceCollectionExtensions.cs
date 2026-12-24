using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SurveyReporter.Core;

namespace SurveyReporter.Api;

public static class LamaPollServiceCollectionExtensions
{
    /// <summary>The LamaPoll client, its settings and their health check (part of /api/health).</summary>
    public static IServiceCollection AddLamaPoll(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LamaPollOptions>().Bind(configuration.GetSection(LamaPollOptions.SectionName)).ValidateDataAnnotations();
        services.AddHttpClient<LamaPollClient, LamaPollClient>(
            (http, provider) => new LamaPollClient(http, provider.GetRequiredService<IOptions<LamaPollOptions>>().Value));
        services.AddHealthChecks().AddCheck<LamaPollHealthCheck>("lamapoll");
        return services;
    }
}

/// <summary>The LamaPoll settings are complete and the API key's Key Vault reference is resolved.</summary>
internal sealed partial class LamaPollHealthCheck(IOptions<LamaPollOptions> options, ILogger<LamaPollHealthCheck> logger) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            _ = options.Value;
            return Task.FromResult(HealthCheckResult.Healthy());
        }
        catch (OptionsValidationException exception)
        {
            // The validation messages are fixed texts and never contain the key.
            LogInvalidSettings(logger, string.Join("; ", exception.Failures));
            return Task.FromResult(HealthCheckResult.Unhealthy());
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The LamaPoll settings are invalid: {Failures}")]
    private static partial void LogInvalidSettings(ILogger logger, string failures);
}
