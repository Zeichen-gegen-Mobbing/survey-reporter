using System.ComponentModel.DataAnnotations;

namespace SurveyReporter.Core;

/// <summary>
/// LamaPoll settings (section <c>LamaPoll</c>).
/// </summary>
/// <remarks>
/// Never return or log the API key!
/// </remarks>
public sealed class LamaPollOptions
{
    public const string SectionName = "LamaPoll";

    /// <summary>
    /// The LamaPoll API key
    /// </summary>
    [Required(ErrorMessage = "The LamaPoll API key is not set.")]
    [RegularExpression(@"(?i)^(?!\s*@microsoft\.keyvault\()[\s\S]*$", ErrorMessage = "The LamaPoll API key is an unresolved Key Vault reference.")]
    public string ApiKey { get; set; } = string.Empty;
}
