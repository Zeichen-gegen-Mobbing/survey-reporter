namespace SurveyReporter.Core;

/// <summary>The survey can't be read from its provider. The message must never contain answers (NFR-22), because it is logged.</summary>
public sealed class SurveyProviderException(SurveyProviderError error, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public SurveyProviderError Error { get; } = error;
}
