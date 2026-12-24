using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace SurveyReporter.Api.Tests;

/// <summary>
/// NFR-34: only signed-in Social Visionaries using the frontend may call the API.
/// Tokens are minted in the test with a generated key; all IDs are synthetic placeholders.
/// </summary>
public class ApiAuthenticationTests
{
    private const string Issuer = "https://issuer.test/00000000-0000-0000-0000-000000000001/v2.0";
    private const string Audience = "00000000-0000-0000-0000-0000000000a1";
    private const string FrontendClientId = "00000000-0000-0000-0000-0000000000b1";

    private static readonly RsaSecurityKey _signingKey = new(RSA.Create(2048)) { KeyId = "test-key" };
    private static readonly RsaSecurityKey _otherKey = new(RSA.Create(2048)) { KeyId = "test-key" };

    [Test]
    public async Task AllowsASocialVisionaryUsingTheFrontend()
    {
        var context = Request(Token());

        var status = await ApiAuthentication.AuthorizeAsync(context);

        await Assert.That(status).IsNull();
        await Assert.That(context.User.Identity?.IsAuthenticated).IsTrue();
    }

    [Test]
    public async Task RejectsARequestWithoutToken()
    {
        var context = Request(token: null);

        var status = await ApiAuthentication.AuthorizeAsync(context);

        await Assert.That(status).IsEqualTo(StatusCodes.Status401Unauthorized);
        await Assert.That(context.Response.Headers.WWWAuthenticate.ToString()).StartsWith("Bearer");
    }

    [Test]
    public async Task RejectsAMalformedToken()
    {
        await Assert.That(await ApiAuthentication.AuthorizeAsync(Request("not-a-token")))
            .IsEqualTo(StatusCodes.Status401Unauthorized);
    }

    [Test]
    public async Task RejectsATokenForAnotherAudience()
    {
        var token = Token(audience: "00000000-0000-0000-0000-0000000000ff");

        await Assert.That(await ApiAuthentication.AuthorizeAsync(Request(token)))
            .IsEqualTo(StatusCodes.Status401Unauthorized);
    }

    [Test]
    public async Task RejectsATokenFromAnotherIssuer()
    {
        var token = Token(issuer: "https://issuer.test/00000000-0000-0000-0000-0000000000ff/v2.0");

        await Assert.That(await ApiAuthentication.AuthorizeAsync(Request(token)))
            .IsEqualTo(StatusCodes.Status401Unauthorized);
    }

    [Test]
    public async Task RejectsAnExpiredToken()
    {
        var token = Token(expires: DateTime.UtcNow.AddHours(-1));

        await Assert.That(await ApiAuthentication.AuthorizeAsync(Request(token)))
            .IsEqualTo(StatusCodes.Status401Unauthorized);
    }

    [Test]
    public async Task RejectsATokenSignedWithAnotherKey()
    {
        var token = Token(key: _otherKey);

        await Assert.That(await ApiAuthentication.AuthorizeAsync(Request(token)))
            .IsEqualTo(StatusCodes.Status401Unauthorized);
    }

    [Test]
    public async Task RejectsAnUnsignedToken()
    {
        var token = new JsonWebTokenHandler().CreateToken(Descriptor(key: null));

        await Assert.That(await ApiAuthentication.AuthorizeAsync(Request(token)))
            .IsEqualTo(StatusCodes.Status401Unauthorized);
    }

    [Test]
    public async Task ForbidsAUserWithoutTheSocialVisionaryRole()
    {
        var token = Token(roles: ["Reader"]);

        await Assert.That(await ApiAuthentication.AuthorizeAsync(Request(token)))
            .IsEqualTo(StatusCodes.Status403Forbidden);
    }

    [Test]
    public async Task ForbidsAUserWithoutAnyRole()
    {
        var token = Token(roles: []);

        await Assert.That(await ApiAuthentication.AuthorizeAsync(Request(token)))
            .IsEqualTo(StatusCodes.Status403Forbidden);
    }

    [Test]
    public async Task ForbidsATokenRequestedByAnotherClient()
    {
        var token = Token(authorizedParty: "00000000-0000-0000-0000-0000000000ff");

        await Assert.That(await ApiAuthentication.AuthorizeAsync(Request(token)))
            .IsEqualTo(StatusCodes.Status403Forbidden);
    }

    [Test]
    public async Task ForbidsATokenWithoutClient()
    {
        var token = Token(authorizedParty: null);

        await Assert.That(await ApiAuthentication.AuthorizeAsync(Request(token)))
            .IsEqualTo(StatusCodes.Status403Forbidden);
    }

    [Test]
    public async Task ForbidsATokenWithoutTheApiScope()
    {
        var token = Token(scope: "other_scope");

        await Assert.That(await ApiAuthentication.AuthorizeAsync(Request(token)))
            .IsEqualTo(StatusCodes.Status403Forbidden);
    }

    [Test]
    [Arguments("Auth:Authority")]
    [Arguments("Auth:Audience")]
    [Arguments("Auth:ClientId")]
    public async Task FailsClosedWhenTheConfigurationIsIncomplete(string missingSetting)
    {
        var context = Request(Token(), Settings().Where(setting => setting.Key != missingSetting));

        await Assert.That(await ApiAuthentication.AuthorizeAsync(context))
            .IsEqualTo(StatusCodes.Status500InternalServerError);
    }

    [Test]
    public async Task LogsWhichSettingsAreMissingButNoValues()
    {
        var logs = new CapturingLoggerProvider();
        var settings = Settings().Where(setting => setting.Key is not "Auth:Audience" and not "Auth:ClientId");
        var context = Request(Token(), settings, logs);

        await ApiAuthentication.AuthorizeAsync(context);

        var warning = logs.Entries.SingleOrDefault(entry => entry.Level == LogLevel.Warning);
        await Assert.That(warning).IsNotNull();
        await Assert.That(warning!.Message).Contains("Auth:Audience").And.Contains("Auth:ClientId");
        await Assert.That(warning.Message).DoesNotContain("Auth:Authority").And.DoesNotContain(Issuer);
    }

    [Test]
    public async Task LogsTheIncompleteConfigurationOnEveryRequest()
    {
        var logs = new CapturingLoggerProvider();
        var settings = Settings().Where(setting => setting.Key != "Auth:ClientId").ToList();
        var first = Request(Token(), settings, logs);
        var second = new DefaultHttpContext { RequestServices = first.RequestServices };

        await ApiAuthentication.AuthorizeAsync(first);

        await Assert.That(await ApiAuthentication.AuthorizeAsync(second)).IsEqualTo(StatusCodes.Status500InternalServerError);
        await Assert.That(logs.Entries.Count(entry => entry.Level == LogLevel.Warning)).IsEqualTo(2);
    }

    [Test]
    public async Task FailsOnStartupWhenSettingsAreMissing()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(Settings().Where(setting => setting.Key != "Auth:Audience"))
            .Build();
        using var services = new ServiceCollection().AddLogging().AddApiAuthentication(configuration).BuildServiceProvider();

        var validate = () => services.GetRequiredService<IStartupValidator>().Validate();

        await Assert.That(validate).Throws<OptionsValidationException>().WithMessageContaining("Auth:Audience");
        await Assert.That(validate).Throws<OptionsValidationException>().WithMessageNotContaining(Issuer);
    }

    [Test]
    public async Task FunctionsMarkedAllowAnonymousAreAnonymous()
    {
        var anonymous = ApiAuthentication.AnonymousFunctionsIn([typeof(SampleFunctions)]);

        await Assert.That(anonymous).IsEquivalentTo(["Open"]);
    }

    [Test]
    public async Task OnlyTheHealthCheckIsAnonymous()
    {
        await Assert.That(ApiAuthentication.AnonymousFunctions).IsEquivalentTo(["Health"]);
        await Assert.That(ApiAuthentication.IsAnonymous("Health")).IsTrue();
        await Assert.That(ApiAuthentication.IsAnonymous("Access")).IsFalse();
        await Assert.That(ApiAuthentication.IsAnonymous("health")).IsFalse();
    }

    [Test]
    [Arguments("http://localhost:7072/.well-known/openid-configuration", false)]
    [Arguments("http://127.0.0.1:7072/.well-known/openid-configuration", false)]
    [Arguments("https://login.microsoftonline.com/x/v2.0/.well-known/openid-configuration", true)]
    [Arguments("http://issuer.test/.well-known/openid-configuration", true)]
    public async Task RequiresHttpsMetadataExceptOnLoopback(string metadataAddress, bool requireHttps)
    {
        await Assert.That(ApiAuthentication.RequiresHttpsMetadata(metadataAddress)).IsEqualTo(requireHttps);
    }

    private static Dictionary<string, string?> Settings() => new()
    {
        ["Auth:Authority"] = Issuer,
        ["Auth:Audience"] = Audience,
        ["Auth:ClientId"] = FrontendClientId,
    };

    private static DefaultHttpContext Request(
        string? token,
        IEnumerable<KeyValuePair<string, string?>>? settings = null,
        ILoggerProvider? logs = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings ?? Settings()).Build();
        var services = new ServiceCollection()
            .AddLogging(logging =>
            {
                if (logs is not null)
                {
                    logging.AddProvider(logs);
                }
            })
            .AddSingleton<IConfiguration>(configuration)
            .AddApiAuthentication(configuration);

        // Instead of downloading the issuer's metadata, use the test issuer and key. Configure (not PostConfigure),
        // so that JwtBearer's own post-configuration uses this configuration instead of creating a downloader.
        services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            options.Configuration = new OpenIdConnectConfiguration { Issuer = Issuer, SigningKeys = { _signingKey } });

        var context = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        if (token is not null)
        {
            context.Request.Headers.Authorization = $"Bearer {token}";
        }

        return context;
    }

    private static string Token(
        string issuer = Issuer,
        string audience = Audience,
        string? authorizedParty = FrontendClientId,
        string[]? roles = null,
        string scope = "access_as_user",
        DateTime? expires = null,
        RsaSecurityKey? key = null) =>
        new JsonWebTokenHandler().CreateToken(
            Descriptor(key ?? _signingKey, issuer, audience, authorizedParty, roles ?? ["SocialVisionary"], scope, expires));

    private static SecurityTokenDescriptor Descriptor(
        RsaSecurityKey? key,
        string issuer = Issuer,
        string audience = Audience,
        string? authorizedParty = FrontendClientId,
        string[]? roles = null,
        string scope = "access_as_user",
        DateTime? expires = null)
    {
        var expiry = expires ?? DateTime.UtcNow.AddMinutes(30);
        var claims = new Dictionary<string, object>
        {
            ["sub"] = "synthetic-subject",
            ["name"] = "[NAME]",
            ["scp"] = scope,
            ["roles"] = roles ?? ["SocialVisionary"],
        };
        if (authorizedParty is not null)
        {
            claims["azp"] = authorizedParty;
        }

        return new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Claims = claims,
            NotBefore = expiry.AddHours(-1),
            IssuedAt = expiry.AddHours(-1),
            Expires = expiry,
            SigningCredentials = key is null ? null : new SigningCredentials(key, SecurityAlgorithms.RsaSha256),
        };
    }

    private sealed record LogEntry(LogLevel Level, string Message);

    private sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
    {
        public List<LogEntry> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add(new LogEntry(logLevel, formatter(state, exception)));

        public void Dispose()
        {
        }
    }

    // Sample functions; they only carry attributes and are never called.
    internal static class SampleFunctions
    {
        [AllowAnonymous]
        [Function("Open")]
        public static IActionResult Open(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "open")] HttpRequest request) => new OkResult();

        [Function("Protected")]
        public static IActionResult Protected(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "protected")] HttpRequest request) => new OkResult();
    }
}
