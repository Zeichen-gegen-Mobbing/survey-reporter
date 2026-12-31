namespace SurveyReporter.Core;

public sealed record FreeTextAnswer(QuestionInformation Question, IReadOnlyList<string> Texts)
    : Answer(Question);
