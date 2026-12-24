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
using SurveyReporter.OpenApi;

namespace SurveyReporter.Api.Tests;

/// <summary>
/// /api/health is anonymous (deploy smoke test, local readiness checks). It answers 200 only if the API can work:
/// the LamaPoll API key is readable and token validation is configured with the issuer's signing keys.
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

        foreach (var response in new[] { healthy, unhealthy })
        {
            await Assert.That(response.Body).IsEmpty();
            foreach (var header in response.Headers)
            {
                await Assert.That(header.Value.ToString()).DoesNotContain("SYNTHETIC").Because(header.Key);
            }

            await Assert.That(string.Join("\n", response.Logs)).DoesNotContain("SYNTHETIC");
        }
    }

    [Test]
    public async Task IsDescribedWithoutResponseContent()
    {
        var operation = ApiDocument.Generate()["paths"]?["/health"]?["get"];

        await Assert.That(operation).IsNotNull();
        await Assert.That(operation!["operationId"]!.GetValue<string>()).IsEqualTo("getHealth");
        await Assert.That(operation["responses"]!["200"]!["content"]).IsNull();
        await Assert.That(operation["responses"]!["500"]).IsNotNull();
        await Assert.That(operation["responses"]!["500"]!["content"]).IsNull();
    }

    private static Dictionary<string, string?> AuthSettings() => new()
    {
        ["Auth:Authority"] = Issuer,
        ["Auth:Audience"] = "00000000-0000-0000-0000-0000000000a1",
        ["Auth:ClientId"] = "00000000-0000-0000-0000-0000000000b1",
    };

    private static async Task<(int StatusCode, string Body, IHeaderDictionary Headers, List<string> Logs)> Invoke(
        string? apiKey,
        Dictionary<string, string?>? authSettings = null,
        IConfigurationManager<OpenIdConnectConfiguration>? issuer = null)
    {
        var settings = new Dictionary<string, string?>(authSettings ?? AuthSettings()) { ["LamaPoll:ApiKey"] = apiKey };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var logs = new CapturingLoggerProvider();
        var services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(logs))
            .AddApiAuthentication(configuration)
            .AddApiHealthChecks(configuration);
        services.AddMvcCore();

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
