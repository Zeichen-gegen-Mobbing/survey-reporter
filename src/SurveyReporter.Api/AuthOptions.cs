using Microsoft.Extensions.Options;

namespace SurveyReporter.Api;

/// <summary>
/// Token validation settings (section <c>Auth</c>), all public values:
/// <list type="bullet">
/// <item><c>Authority</c>: the token issuer, e.g. <c>https://login.microsoftonline.com/[TENANT_ID]/v2.0</c>.</item>
/// <item><c>MetadataAddress</c> (optional): where to read the issuer's metadata, if not below the authority.</item>
/// <item><c>Audience</c>: the API's client ID.</item>
/// <item><c>ClientId</c>: the frontend's client ID. Only tokens it requested (<c>azp</c>) are accepted.</item>
/// </list>
/// </summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public string? Authority { get; set; }

    public string? MetadataAddress { get; set; }

    public string? Audience { get; set; }

    public string? ClientId { get; set; }
}

/// <summary>Reports missing settings by name only, never with values.</summary>
internal sealed class AuthOptionsValidator : IValidateOptions<AuthOptions>
{
    public ValidateOptionsResult Validate(string? name, AuthOptions options)
    {
        var missing = new[]
            {
                (Key: nameof(AuthOptions.Authority), options.Authority),
                (Key: nameof(AuthOptions.Audience), options.Audience),
                (Key: nameof(AuthOptions.ClientId), options.ClientId),
            }
            .Where(setting => string.IsNullOrWhiteSpace(setting.Item2))
            .Select(setting => $"{AuthOptions.SectionName}:{setting.Key}")
            .ToList();
        return missing.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"Missing settings: {string.Join(", ", missing)}");
    }
}
