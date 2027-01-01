using System.Text.Json.Serialization;

namespace SurveyReporter.Core;

/// <summary>Why the survey can't be read from its provider.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SurveyProviderError>))]
public enum SurveyProviderError
{
    /// <summary>The provider can't be reached or answers with an error.</summary>
    Unavailable,

    /// <summary>The provider rejects the API key.</summary>
    AccessDenied,

    SurveyNotFound,

    SurveyNotUnique,

    /// <summary>The provider's answer has another format, e.g. columns are missing.</summary>
    UnexpectedData,
}
