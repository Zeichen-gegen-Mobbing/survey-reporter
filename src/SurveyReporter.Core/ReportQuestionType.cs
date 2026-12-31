using System.Text.Json.Serialization;

namespace SurveyReporter.Core;

[JsonConverter(typeof(JsonStringEnumConverter<ReportQuestionType>))]
public enum ReportQuestionType
{
    SingleChoice,
    MultipleChoice,
    Matrix,
    FreeText,
}
