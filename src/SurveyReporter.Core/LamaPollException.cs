using System.Text.Json.Serialization;

namespace SurveyReporter.Core;

/// <summary>Why the responses can't be read from LamaPoll.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<LamaPollError>))]
public enum LamaPollError
{
    /// <summary>LamaPoll can't be reached or answers with an error.</summary>
    Unavailable,

    /// <summary>LamaPoll rejects the API key.</summary>
    AccessDenied,

    /// <summary>No survey has the configured name.</summary>
    SurveyNotFound,

    /// <summary>Several surveys have the configured name.</summary>
    SurveyNotUnique,

    /// <summary>LamaPoll's answer has another format, e.g. columns are missing.</summary>
    UnexpectedData,
}

/// <summary>The responses can't be read from LamaPoll. The message must never contain answers (NFR-22), because it is logged.</summary>
public sealed class LamaPollException(LamaPollError error, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public LamaPollError Error { get; } = error;
}
