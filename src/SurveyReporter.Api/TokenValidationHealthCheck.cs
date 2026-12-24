using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace SurveyReporter.Api;

/// <summary>The issuer's metadata with its signing keys can be read (registered by AddApiAuthentication).</summary>
internal sealed class TokenValidationHealthCheck(IOptionsMonitor<JwtBearerOptions> jwtBearer) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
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
