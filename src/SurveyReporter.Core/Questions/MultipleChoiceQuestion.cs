namespace SurveyReporter.Core.Questions;

/// <summary>A question with any number of options to choose.</summary>
public sealed record MultipleChoiceQuestion(string Key, string Text, IReadOnlyList<AnswerOption> Options)
    : ChoiceQuestion(Key, Text, Options);
