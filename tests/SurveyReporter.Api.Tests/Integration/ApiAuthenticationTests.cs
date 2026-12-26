using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace SurveyReporter.Api.Tests.Integration;

/// <summary>
/// NFR-34: only signed-in Social Visionaries may call the API. Integration: the real JWT bearer handler and options in a
/// DI container; tokens are minted in the test with a generated key, all IDs are synthetic placeholders.
/// </summary>
public class ApiAuthenticationTests
{
    private const string Issuer = "https://issuer.test/00000000-0000-0000-0000-000000000001/v2.0";
    private const string Audience = "00000000-0000-0000-0000-0000000000a1";

    private static readonly RsaSecurityKey _signingKey = new(RSA.Create(2048)) { KeyId = "test-key" };
    private static readonly RsaSecurityKey _otherKey = new(RSA.Create(2048)) { KeyId = "test-key" };

    [Test]
    public async Task AllowsASocialVisionary()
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
    [Arguments("00000000-0000-0000-0000-0000000000ff")]
    [Arguments(null)]
    public async Task AllowsATokenRequestedByAnyClient(string? authorizedParty)
    {
        // Any client app may call the API for a Social Visionary (maintainer's decision in #35).
        var token = Token(authorizedParty: authorizedParty);

        await Assert.That(await ApiAuthentication.AuthorizeAsync(Request(token))).IsNull();
    }

    [Test]
    public async Task ForbidsATokenWithoutTheApiScope()
    {
        var token = Token(scope: "other_scope");

        await Assert.That(await ApiAuthentication.AuthorizeAsync(Request(token)))
            .IsEqualTo(StatusCodes.Status403Forbidden);
    }

    [Test]
    public async Task FailsOnStartupWhenSettingsAreMissing()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(Settings().Where(setting => setting.Key != "Auth:Audience"))
            .Build();
        using var services = new ServiceCollection().AddLogging().AddApiAuthentication(configuration).BuildServiceProvider();

        var validate = () => services.GetRequiredService<IStartupValidator>().Validate();

        await Assert.That(validate).Throws<OptionsValidationException>().WithMessageContaining("Audience");
        await Assert.That(validate).Throws<OptionsValidationException>().WithMessageNotContaining(Issuer);
    }

    [Test]
    [Arguments("Auth:Authority", "not-a-url")]
    [Arguments("Auth:Authority", "")]
    [Arguments("Auth:MetadataAddress", "not-a-url")]
    [Arguments("Auth:Audience", "   ")]
    public async Task FailsOnStartupWithAnInvalidSetting(string key, string value)
    {
        var validate = StartupValidation(new Dictionary<string, string?>(Settings()) { [key] = value });

        await Assert.That(validate).Throws<OptionsValidationException>().WithMessageContaining(key["Auth:".Length..]);
    }

    [Test]
    public async Task StartsWithValidSettings()
    {
        var validate = StartupValidation(new Dictionary<string, string?>(Settings())
        {
            ["Auth:MetadataAddress"] = "http://127.0.0.1:7072/mock-issuer/.well-known/openid-configuration",
        });

        await Assert.That(validate).ThrowsNothing();
    }

    [Test]
    public async Task OnlyTheHealthCheckIsAnonymous()
    {
        await Assert.That(ApiAuthentication.AnonymousFunctions).IsEquivalentTo(["Health"]);
        await Assert.That(ApiAuthentication.IsAnonymous("Health")).IsTrue();
        await Assert.That(ApiAuthentication.IsAnonymous("Classes")).IsFalse();
        await Assert.That(ApiAuthentication.IsAnonymous("health")).IsFalse();
    }

    private static Dictionary<string, string?> Settings() => new()
    {
        ["Auth:Authority"] = Issuer,
        ["Auth:Audience"] = Audience,
    };

    private static Action StartupValidation(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection().AddLogging().AddApiAuthentication(configuration).BuildServiceProvider();
        return () => services.GetRequiredService<IStartupValidator>().Validate();
    }

    private static DefaultHttpContext Request(string? token)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(Settings()).Build();
        var services = new ServiceCollection()
            .AddLogging()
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
        string? authorizedParty = null,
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
        string? authorizedParty = null,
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
}
