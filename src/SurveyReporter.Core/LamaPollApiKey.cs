namespace SurveyReporter.Core;

/// <summary>
/// Checks on the LamaPoll API key. Never return, log or derive anything from the key itself (NFR-22, NFR-31, NFR-32).
/// </summary>
public static class LamaPollApiKey
{
    /// <summary>Whether a key is set, i.e. not missing, empty or only whitespace.</summary>
    public static bool IsConfigured(string? apiKey) => !string.IsNullOrWhiteSpace(apiKey);
}
