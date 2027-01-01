namespace SurveyReporter.Core.Questions;

/// <summary>A question with one option to choose, or a row of a <see cref="MatrixQuestion"/>.</summary>
public sealed record SingleChoiceQuestion(string Key, string Text, IReadOnlyList<AnswerOption> Options)
    : ChoiceQuestion(Key, Text, Options);
