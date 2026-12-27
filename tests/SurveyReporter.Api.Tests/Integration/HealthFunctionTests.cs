using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using SurveyReporter.Api.Functions;

namespace SurveyReporter.Api.Tests.Integration;

/// <summary>
/// /api/health is anonymous (deploy smoke test, local readiness checks). It answers 200 only if the API can work:
/// LamaPoll answers with the configured key and survey, and token validation is configured with the issuer's signing keys.
/// It must never return or log the key or anything derived from it (NFR-31/32).
/// </summary>
public class HealthFunctionTests
{
    // Synthetic values, never a real key or tenant.
    private const string SyntheticKey = "SYNTHETIC-LAMAPOLL-KEY-0123456789";
    private const string Issuer = "https://issuer.test/00000000-0000-0000-0000-000000000001/v2.0";

    [Test]
    public async Task ReturnsOkWhenTheApiCanWork()
    {
        var response = await Invoke(SyntheticKey);

        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status200OK);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments("@Microsoft.KeyVault(VaultName=[VAULT];SecretName=[SECRET])")]
    public async Task Returns500WhenTheApiKeyIsNotReadable(string? apiKey)
    {
        var response = await Invoke(apiKey);

        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status500InternalServerError);
    }

    [Test]
    public async Task Returns500WhenLamaPollIsDown()
    {
        var response = await Invoke(SyntheticKey, lamaPollStatus: HttpStatusCode.ServiceUnavailable);

        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status500InternalServerError);
    }

    [Test]
    public async Task Returns500WhenTokenValidationSettingsAreMissing()
    {
        var response = await Invoke(SyntheticKey, authSettings: []);

        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status500InternalServerError);
    }

    [Test]
    public async Task Returns500WhenTheIssuersMetadataCannotBeRead()
    {
        var response = await Invoke(SyntheticKey, issuer: new FailingConfigurationManager());

        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status500InternalServerError);
    }

    [Test]
    public async Task Returns500WhenTheIssuerHasNoSigningKeys()
    {
        var response = await Invoke(
            SyntheticKey,
            issuer: new StaticConfigurationManager<OpenIdConnectConfiguration>(new OpenIdConnectConfiguration { Issuer = Issuer }));

        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status500InternalServerError);
    }

    [Test]
    public async Task NeverReturnsOrLogsTheKey()
    {
        var healthy = await Invoke(SyntheticKey);
        var unhealthy = await Invoke(SyntheticKey, authSettings: []);
        var lamaPollDown = await Invoke(SyntheticKey, lamaPollStatus: HttpStatusCode.ServiceUnavailable);

        foreach (var response in new[] { healthy, unhealthy, lamaPollDown })
        {
            await Assert.That(response.Body).IsEmpty();
            foreach (var header in response.Headers)
            {
                await Assert.That(header.Value.ToString()).DoesNotContain("SYNTHETIC").Because(header.Key);
            }

            await Assert.That(string.Join("\n", response.Logs)).DoesNotContain("SYNTHETIC");
        }
    }

    private static Dictionary<string, string?> AuthSettings() => new()
    {
        ["Auth:Authority"] = Issuer,
        ["Auth:Audience"] = "00000000-0000-0000-0000-0000000000a1",
    };

    private static async Task<(int StatusCode, string Body, IHeaderDictionary Headers, List<string> Logs)> Invoke(
        string? apiKey,
        Dictionary<string, string?>? authSettings = null,
        IConfigurationManager<OpenIdConnectConfiguration>? issuer = null,
        HttpStatusCode lamaPollStatus = HttpStatusCode.OK)
    {
        var settings = new Dictionary<string, string?>(authSettings ?? AuthSettings())
        {
            ["LamaPoll:ApiKey"] = apiKey,
            ["LamaPoll:BaseUrl"] = "https://lamapoll.test/api/v2",
            ["LamaPoll:SurveyName"] = "test-survey",
        };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var logs = new CapturingLoggerProvider();
        var services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(logs))
            .AddApiAuthentication(configuration)
            .AddLamaPoll(configuration);
        services.AddMvcCore();
        using var handler = new LamaPollWithTheSurvey(lamaPollStatus);
        services.ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(() => handler));

        // Instead of downloading the issuer's metadata, use a test configuration with a generated key.
        var signingKey = new RsaSecurityKey(RSA.Create(2048));
        services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            options.ConfigurationManager = issuer ?? new StaticConfigurationManager<OpenIdConnectConfiguration>(
                new OpenIdConnectConfiguration { Issuer = Issuer, SigningKeys = { signingKey } }));

        using var provider = services.BuildServiceProvider();
        using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = provider };
        context.Response.Body = body;

        var result = await new HealthFunction(provider.GetRequiredService<HealthCheckService>()).Run(context.Request);
        await result.ExecuteResultAsync(new ActionContext { HttpContext = context });

        return (context.Response.StatusCode, Encoding.UTF8.GetString(body.ToArray()), context.Response.Headers, logs.Messages);
    }

    private sealed class LamaPollWithTheSurvey(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent("""[{"id":7,"name":"test-survey"}]""", Encoding.UTF8, "application/json"),
            });
    }

    private sealed class FailingConfigurationManager : IConfigurationManager<OpenIdConnectConfiguration>
    {
        public Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel) =>
            throw new InvalidOperationException("Metadata not reachable (test).");

        public void RequestRefresh()
        {
        }
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
    {
        public List<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add($"{formatter(state, exception)} {exception}");

        public void Dispose()
        {
        }
    }
}
