using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace SurveyReporter.Api;

/// <summary>
/// Validates the access token of every request in code (decision 0001) and allows only Social Visionaries
/// who use the frontend (NFR-34). Configuration, all public values (section <c>Auth</c>):
/// <list type="bullet">
/// <item><c>Authority</c>: the token issuer, e.g. <c>https://login.microsoftonline.com/[TENANT_ID]/v2.0</c>.</item>
/// <item><c>MetadataAddress</c> (optional): where to read the issuer's metadata, if not below the authority.</item>
/// <item><c>Audience</c>: the API's client ID.</item>
/// <item><c>ClientId</c>: the frontend's client ID. Only tokens it requested (<c>azp</c>) are accepted.</item>
/// </list>
/// </summary>
public static partial class ApiAuthentication
{
    private static readonly string[] _requiredSettings = ["Authority", "Audience", "ClientId"];
    public const string SectionName = "Auth";
    public const string RequiredRole = "SocialVisionary";
    public const string RequiredScope = "access_as_user";

    /// <summary>Functions that run without a token. Everything else requires one (secure by default).</summary>
    public static IReadOnlySet<string> AnonymousFunctions { get; } = new HashSet<string>(StringComparer.Ordinal) { HealthFunction.Name };

    public static bool IsAnonymous(string functionName) => AnonymousFunctions.Contains(functionName);

    public static IServiceCollection AddApiAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        services.AddSingleton<IncompleteConfigurationWarning>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = section["Authority"];
                var metadataAddress = section["MetadataAddress"];
                if (!string.IsNullOrWhiteSpace(metadataAddress))
                {
                    options.MetadataAddress = metadataAddress;
                }

                options.RequireHttpsMetadata = RequiresHttpsMetadata(
                    options.MetadataAddress ?? $"{options.Authority?.TrimEnd('/')}/.well-known/openid-configuration");
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidAudience = section["Audience"],
                    ValidateAudience = true,
                    ValidateIssuer = true,
                    ValidateLifetime = true,
                    RequireSignedTokens = true,
                    RequireExpirationTime = true,
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    NameClaimType = "name",
                    RoleClaimType = "roles",
                };
            });
        return services;
    }

    /// <summary>Metadata (and with it the signing keys) must come over HTTPS, except from a local test issuer.</summary>
    public static bool RequiresHttpsMetadata(string metadataAddress) =>
        !Uri.TryCreate(metadataAddress, UriKind.Absolute, out var uri) || !(uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp);

    /// <summary>
    /// Authenticates and authorizes the request. Returns <see langword="null"/> if it may continue,
    /// otherwise the status code to answer with.
    /// </summary>
    public static async Task<int?> AuthorizeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var section = context.RequestServices.GetRequiredService<IConfiguration>().GetSection(SectionName);
        var clientId = section["ClientId"];
        var missing = _requiredSettings.Where(key => string.IsNullOrWhiteSpace(section[key])).ToList();
        if (missing.Count > 0)
        {
            // Fail closed: without a complete configuration no request gets through.
            // Log the names of the missing settings only, never values.
            if (context.RequestServices.GetRequiredService<IncompleteConfigurationWarning>().TryClaim())
            {
                var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ApiAuthentication));
                LogIncompleteConfiguration(logger, string.Join(", ", missing.Select(key => $"{SectionName}:{key}")));
            }

            return StatusCodes.Status500InternalServerError;
        }

        var result = await context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme).ConfigureAwait(false);
        if (!result.Succeeded || result.Principal?.Identity?.IsAuthenticated != true)
        {
            context.Response.Headers.WWWAuthenticate = "Bearer";
            return StatusCodes.Status401Unauthorized;
        }

        if (!IsAllowed(result.Principal, clientId!))
        {
            return StatusCodes.Status403Forbidden;
        }

        context.User = result.Principal;
        return null;
    }

    private static bool IsAllowed(ClaimsPrincipal user, string clientId) =>
        string.Equals(user.FindFirst("azp")?.Value, clientId, StringComparison.Ordinal)
        && user.FindAll("roles").Any(role => role.Value == RequiredRole)
        && user.FindAll("scp").SelectMany(scope => scope.Value.Split(' ')).Contains(RequiredScope, StringComparer.Ordinal);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Token validation is not configured, so every protected request is rejected. Missing settings: {MissingSettings}")]
    private static partial void LogIncompleteConfiguration(ILogger logger, string missingSettings);

    /// <summary>Logs the incomplete configuration once per host instead of on every request.</summary>
    private sealed class IncompleteConfigurationWarning
    {
        private int _logged;

        public bool TryClaim() => Interlocked.Exchange(ref _logged, 1) == 0;
    }
}
