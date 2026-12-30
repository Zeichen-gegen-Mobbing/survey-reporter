using System.Text.Json.Serialization;

namespace SurveyReporter.Core;

/// <summary>What the report of a class may contain, so that nobody can be recognized (issue #10).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ReportContent>))]
public enum ReportContent
{
    /// <summary>Too few finished responses for a report.</summary>
    None,

    /// <summary>No counts and no free text.</summary>
    PercentagesOnly,

    Full,
}

public static class ReportContentExtensions
{
    extension(ReportContent)
    {
        public static ReportContent For(int finishedResponses) => finishedResponses switch
        {
            < 5 => ReportContent.None,
            < 10 => ReportContent.PercentagesOnly,
            _ => ReportContent.Full,
        };
    }
}
