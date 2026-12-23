using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using SurveyReporter.Core;

namespace SurveyReporter.Api;

public sealed class HealthFunction(IConfiguration configuration)
{
    /// <summary>Function name, also used by <see cref="ApiAuthentication.AnonymousFunctions"/>.</summary>
    public const string Name = "Health";

    /// <summary>App setting <c>LamaPoll__ApiKey</c>, a Key Vault reference in Azure (see infra/function_app.tf).</summary>
    internal const string ApiKeySetting = "LamaPoll:ApiKey";

    // "If a reference isn't resolved properly, the reference string is used instead."
    // https://learn.microsoft.com/azure/app-service/app-service-key-vault-references#troubleshoot-key-vault-references
    private const string UnresolvedKeyVaultReferencePrefix = "@Microsoft.KeyVault(";

    // Anonymous on purpose: the deploy smoke test and local readiness checks call it without a token.
    // It only tells whether the LamaPoll API key is set. Never return or log the key or anything
    // derived from it (NFR-22, NFR-31, NFR-32).
    /// <summary>Health check: 200 if the API can read the LamaPoll API key, otherwise 500. No body.</summary>
    [Function(Name)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public IActionResult Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "health")] HttpRequest request) =>
        IsApiKeyReadable(configuration[ApiKeySetting])
            ? new OkResult()
            : new StatusCodeResult(StatusCodes.Status500InternalServerError);

    private static bool IsApiKeyReadable(string? apiKey) =>
        LamaPollApiKey.IsConfigured(apiKey)
        && !apiKey!.TrimStart().StartsWith(UnresolvedKeyVaultReferencePrefix, StringComparison.OrdinalIgnoreCase);
}
