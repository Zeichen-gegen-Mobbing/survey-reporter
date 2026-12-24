using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using SurveyReporter.Core;

namespace SurveyReporter.Api;

public static class LamaPollServiceCollectionExtensions
{
    /// <summary>LamaPoll settings and their health check (part of /api/health).</summary>
    public static IServiceCollection AddLamaPoll(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LamaPollOptions>().Bind(configuration.GetSection(LamaPollOptions.SectionName)).ValidateDataAnnotations();
        services.AddHealthChecks().AddCheck<LamaPollHealthCheck>("lamapoll");
        return services;
    }
}

/// <summary>The LamaPoll API key is set and its Key Vault reference is resolved.</summary>
internal sealed class LamaPollHealthCheck(IOptions<LamaPollOptions> options) : IHealthCheck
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
            // The validation messages name the problem only, never the key.
            return Task.FromResult(HealthCheckResult.Unhealthy(string.Join("; ", exception.Failures)));
        }
    }
}
