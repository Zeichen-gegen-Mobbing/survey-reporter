using System.ComponentModel.DataAnnotations;

namespace SurveyReporter.Api;

/// <summary>
/// Token validation settings (section <c>Auth</c>), all public values:
/// <list type="bullet">
/// <item><c>Authority</c>: the token issuer, e.g. <c>https://login.microsoftonline.com/[TENANT_ID]/v2.0</c>.</item>
/// <item><c>MetadataAddress</c> (optional): where to read the issuer's metadata, if not below the authority.</item>
/// <item><c>Audience</c>: the API's client ID.</item>
/// </list>
/// </summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    [Required]
    public string Authority { get; set; } = string.Empty;

    public string MetadataAddress { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;
}
