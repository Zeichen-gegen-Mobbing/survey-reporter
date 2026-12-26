using System.ComponentModel.DataAnnotations;

namespace SurveyReporter.Core;

/// <summary>
/// LamaPoll settings (section <c>LamaPoll</c>).
/// </summary>
/// <remarks>
/// Never return or log the API key! As in the API's other options, <c>required</c> makes code set the values and
/// <see cref="RequiredAttribute"/> rejects settings that are missing in the configuration.
/// </remarks>
public sealed class LamaPollOptions
{
    public const string SectionName = "LamaPoll";

    /// <summary>
    /// The LamaPoll API key
    /// </summary>
    [Required(ErrorMessage = "The LamaPoll API key is not set.")]
    [RegularExpression(@"(?i)^(?!\s*@microsoft\.keyvault\()[\s\S]*$", ErrorMessage = "The LamaPoll API key is an unresolved Key Vault reference.")]
    public required string ApiKey { get; set; }

    /// <summary>
    /// Base URL of the LamaPoll API v2. The API key is sent there, so it must be HTTPS, except for the fake
    /// LamaPoll API on the local machine.
    /// </summary>
    [Required(ErrorMessage = "The LamaPoll base URL is not set.")]
    [RegularExpression(@"https://\S+|http://(localhost|127\.0\.0\.1)(:\d+)?(/\S*)?", ErrorMessage = "The LamaPoll base URL must be an HTTPS URL.")]
    [Url]
    public required string BaseUrl { get; set; }

    /// <summary>The exact name of the survey in LamaPoll.</summary>
    [Required(ErrorMessage = "The LamaPoll survey name is not set.")]
    public required string SurveyName { get; set; }
}
