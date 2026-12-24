namespace SurveyReporter.Core;

/// <summary>
/// LamaPoll settings (section <c>LamaPoll</c>). Never return, log or derive anything from the API key (NFR-31, NFR-32).
/// </summary>
public sealed class LamaPollOptions
{
    public const string SectionName = "LamaPoll";

    /// <summary>The LamaPoll API key; in Azure a Key Vault reference (see infra/function_app.tf).</summary>
    public string? ApiKey { get; set; }

    // "If a reference isn't resolved properly, the reference string is used instead."
    // https://learn.microsoft.com/azure/app-service/app-service-key-vault-references#troubleshoot-key-vault-references
    private const string UnresolvedKeyVaultReferencePrefix = "@Microsoft.KeyVault(";

    /// <summary>
    /// Whether a key is set: not missing, empty, only whitespace or an unresolved Key Vault reference.
    /// The reference check is a plain string comparison, so the core still has no Azure dependency (NFR-11).
    /// </summary>
    public bool IsApiKeyConfigured =>
        !string.IsNullOrWhiteSpace(ApiKey)
        && !ApiKey.TrimStart().StartsWith(UnresolvedKeyVaultReferencePrefix, StringComparison.OrdinalIgnoreCase);
}
