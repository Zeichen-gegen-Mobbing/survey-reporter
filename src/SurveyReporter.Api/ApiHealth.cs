using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using SurveyReporter.Core;

namespace SurveyReporter.Api;

/// <summary>
/// Health checks behind /api/health: everything the API needs to work that can be checked without a user.
/// Descriptions name the problem only, never the API key or anything derived from it (NFR-31, NFR-32).
/// </summary>
public static class ApiHealth
{
    public static IServiceCollection AddApiHealthChecks(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LamaPollOptions>().Bind(configuration.GetSection(LamaPollOptions.SectionName)).ValidateDataAnnotations();
        services.AddHealthChecks()
            .AddCheck<LamaPollApiKeyHealthCheck>("lamapoll-api-key")
            .AddCheck<TokenValidationHealthCheck>("token-validation");
        return services;
    }
}

/// <summary>The LamaPoll API key is set and its Key Vault reference is resolved.</summary>
internal sealed class LamaPollApiKeyHealthCheck(IOptions<LamaPollOptions> options) : IHealthCheck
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

/// <summary>The auth settings are complete and the issuer's metadata with its signing keys can be read.</summary>
internal sealed class TokenValidationHealthCheck(IOptions<AuthOptions> auth, IOptionsMonitor<JwtBearerOptions> jwtBearer) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            _ = auth.Value;
        }
        catch (OptionsValidationException exception)
        {
            return HealthCheckResult.Unhealthy(string.Join("; ", exception.Failures));
        }

        var manager = jwtBearer.Get(JwtBearerDefaults.AuthenticationScheme).ConfigurationManager;
        if (manager is null)
        {
            return HealthCheckResult.Unhealthy("Token validation has no issuer metadata.");
        }

        try
        {
            // Cached by the configuration manager, so this reads the metadata only now and then.
            var configuration = await manager.GetConfigurationAsync(cancellationToken).ConfigureAwait(false);
            return configuration.SigningKeys.Count > 0
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("The issuer's metadata has no signing keys.");
        }
#pragma warning disable CA1031 // Any failure to read the metadata makes the API unhealthy.
        catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
        {
            return HealthCheckResult.Unhealthy("The issuer's metadata can't be read.", exception);
        }
    }
}
