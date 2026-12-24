using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace SurveyReporter.Api;

/// <summary>
/// Validates the access token of every request in code (decision 0001) and allows only Social Visionaries
/// who use the frontend (NFR-34). Settings: <see cref="AuthOptions"/>.
/// </summary>
public static partial class ApiAuthentication
{
    public const string RequiredRole = "SocialVisionary";
    public const string RequiredScope = "access_as_user";

    /// <summary>
    /// Functions marked with <see cref="AllowAnonymousAttribute"/> run without a token. Everything else requires one
    /// (secure by default).
    /// </summary>
    public static IReadOnlySet<string> AnonymousFunctions { get; } = AnonymousFunctionsIn(typeof(ApiAuthentication).Assembly.GetTypes());

    /// <summary>Names of the functions in <paramref name="types"/> that are marked with <see cref="AllowAnonymousAttribute"/>.</summary>
    public static IReadOnlySet<string> AnonymousFunctionsIn(IEnumerable<Type> types) =>
        types
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
            .Where(method => method.GetCustomAttribute<AllowAnonymousAttribute>() is not null)
            .Select(method => method.GetCustomAttribute<FunctionAttribute>()?.Name)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

    public static bool IsAnonymous(string functionName) => AnonymousFunctions.Contains(functionName);

    public static IServiceCollection AddApiAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        // Fail early: the host doesn't start without complete settings.
        services.AddOptions<AuthOptions>().Bind(configuration.GetSection(AuthOptions.SectionName)).ValidateOnStart();
        services.AddSingleton<IValidateOptions<AuthOptions>, AuthOptionsValidator>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptionsMonitor<AuthOptions>>((options, authOptions) => Configure(options, authOptions.CurrentValue));
        return services;
    }

    private static void Configure(JwtBearerOptions options, AuthOptions auth)
    {
        options.Authority = auth.Authority;
        if (!string.IsNullOrWhiteSpace(auth.MetadataAddress))
        {
            options.MetadataAddress = auth.MetadataAddress;
        }

        options.RequireHttpsMetadata = RequiresHttpsMetadata(
            options.MetadataAddress ?? $"{options.Authority?.TrimEnd('/')}/.well-known/openid-configuration");
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidAudience = auth.Audience,
            ValidateAudience = true,
            ValidateIssuer = true,
            ValidateLifetime = true,
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            NameClaimType = "name",
            RoleClaimType = "roles",
        };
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
        AuthOptions auth;
        try
        {
            auth = context.RequestServices.GetRequiredService<IOptions<AuthOptions>>().Value;
        }
        catch (OptionsValidationException exception)
        {
            // Shouldn't happen: the host validates the settings on startup. Fail closed and log every time.
            // The validator names the missing settings only, never values.
            var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ApiAuthentication));
            LogIncompleteConfiguration(logger, string.Join("; ", exception.Failures));

            return StatusCodes.Status500InternalServerError;
        }

        var result = await context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme).ConfigureAwait(false);
        if (!result.Succeeded || result.Principal?.Identity?.IsAuthenticated != true)
        {
            context.Response.Headers.WWWAuthenticate = "Bearer";
            return StatusCodes.Status401Unauthorized;
        }

        if (!IsAllowed(result.Principal, auth.ClientId!))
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Token validation is not configured, so every protected request is rejected. {Failures}")]
    private static partial void LogIncompleteConfiguration(ILogger logger, string failures);
}
