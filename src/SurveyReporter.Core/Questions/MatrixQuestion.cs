namespace SurveyReporter.Core.Questions;

/// <summary>Several rows with the same options.</summary>
public sealed record MatrixQuestion(string Key, string Text, IReadOnlyList<SingleChoiceQuestion> Rows)
    : QuestionInformation(Key, Text);
