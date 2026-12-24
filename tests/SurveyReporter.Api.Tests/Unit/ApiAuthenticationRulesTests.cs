using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace SurveyReporter.Api.Tests.Unit;

/// <summary>Rules of ApiAuthentication that need no token handling: anonymous functions and metadata over HTTPS.</summary>
public class ApiAuthenticationRulesTests
{
    [Test]
    public async Task FunctionsMarkedAllowAnonymousAreAnonymous()
    {
        var anonymous = ApiAuthentication.AnonymousFunctionsIn([typeof(SampleFunctions)]);

        await Assert.That(anonymous).IsEquivalentTo(["Open"]);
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
