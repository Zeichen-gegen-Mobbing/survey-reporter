using System.ComponentModel.DataAnnotations;

namespace SurveyReporter.Core;

/// <summary>
/// LamaPoll settings (section <c>LamaPoll</c>). Never return, log or derive anything from the API key (NFR-31, NFR-32).
/// </summary>
public sealed class LamaPollOptions
{
    public const string SectionName = "LamaPoll";

    /// <summary>
    /// The LamaPoll API key; in Azure a Key Vault reference (see infra/function_app.tf). It must not be an unresolved
    /// reference: "If a reference isn't resolved properly, the reference string is used instead."
    /// (https://learn.microsoft.com/azure/app-service/app-service-key-vault-references#troubleshoot-key-vault-references).
    /// A plain pattern, so the core still has no Azure dependency (NFR-11). The error messages never contain the key.
    /// </summary>
    [Required(ErrorMessage = "The LamaPoll API key is not set.")]
    [RegularExpression(@"(?i)^(?!\s*@microsoft\.keyvault\()[\s\S]*$", ErrorMessage = "The LamaPoll API key is an unresolved Key Vault reference.")]
    public string ApiKey { get; set; } = string.Empty;
}
