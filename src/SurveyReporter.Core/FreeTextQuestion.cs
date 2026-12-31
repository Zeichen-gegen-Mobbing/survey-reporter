namespace SurveyReporter.Core;

public sealed record FreeTextQuestion(string Key, string Text)
    : QuestionInformation(Key, Text);
