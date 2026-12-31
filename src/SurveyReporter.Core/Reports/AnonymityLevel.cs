using System.Text.Json.Serialization;

namespace SurveyReporter.Core.Reports;

/// <summary>How much the report of a class may tell, so that nobody can be recognized (issue #10).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AnonymityLevel>))]
public enum AnonymityLevel
{
    /// <summary>Too few finished responses for a report.</summary>
    NoReport,

    /// <summary>No counts and no free text.</summary>
    PercentagesOnly,

    /// <summary>Also counts and free text.</summary>
    Everything,
}
