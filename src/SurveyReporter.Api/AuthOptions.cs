using System.ComponentModel.DataAnnotations;

namespace SurveyReporter.Api;

/// <summary>
/// Token validation settings (section <c>Auth</c>), all public values.
/// </summary>
/// <remarks>
/// Bound from configuration and validated on startup. <c>required</c> makes code that creates the options set the
/// values; the binder creates them by reflection, so a missing setting stays <see langword="null"/> and
/// <see cref="RequiredAttribute"/> rejects it.
/// </remarks>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>The token issuer, e.g. <c>https://login.microsoftonline.com/[TENANT_ID]/v2.0</c>.</summary>
    [Required]
    [Url]
    public required string Authority { get; set; }

    /// <summary>Optional: where to read the issuer's metadata, if not below the authority (local mock issuer only).</summary>
    [Url]
    public string? MetadataAddress { get; set; }

    /// <summary>The API's client ID (token audience).</summary>
    [Required]
    public required string Audience { get; set; }
}
