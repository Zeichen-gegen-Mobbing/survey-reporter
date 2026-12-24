using System.ComponentModel.DataAnnotations;

namespace SurveyReporter.Api;

/// <summary>
/// Token validation settings (section <c>Auth</c>), all public values.
/// </summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>The token issuer, e.g. <c>https://login.microsoftonline.com/[TENANT_ID]/v2.0</c>.</summary>
    [Required]
    public string Authority { get; set; } = string.Empty;

    /// <summary>Optional: where to read the issuer's metadata, if not below the authority (local mock issuer only).</summary>
    public string MetadataAddress { get; set; } = string.Empty;

    /// <summary>The API's client ID (token audience).</summary>
    [Required]
    public string Audience { get; set; } = string.Empty;
}
