using System.Text.Json.Serialization;

namespace SurveyReporter.Core.Reports;

[JsonConverter(typeof(JsonStringEnumConverter<ReportQuestionType>))]
public enum ReportQuestionType
{
    SingleChoice,
    MultipleChoice,
    Matrix,
    FreeText,
}
