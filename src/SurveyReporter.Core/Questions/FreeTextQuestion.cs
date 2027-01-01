namespace SurveyReporter.Core.Questions;

public sealed record FreeTextQuestion(string Key, string Text)
    : QuestionInformation(Key, Text);
