namespace SurveyReporter.Core;

/// <summary>A single-choice or multiple-choice question, or a row of a <see cref="MatrixQuestion"/>.</summary>
public sealed record ChoiceQuestion(string Key, string Text, IReadOnlyList<AnswerOption> Options, bool IsMultipleChoice)
    : QuestionInformation(Key, Text);
